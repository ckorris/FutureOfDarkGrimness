"""The Phase D net: a small set transformer with a value head and a two-level policy head
(#191 plan sec 11.2).

Written with explicit layers (no nn.TransformerEncoder) so the C# forward pass of step D5 has one
unambiguous reference: every operation here is a Linear, a LayerNorm, a ReLU or a masked softmax.

Token order in the trunk: [global][units...][objectives...][terrain...]. No positional encoding -
position is a feature and the set is unordered. Each token kind has its own input Linear, whose
bias doubles as the kind embedding.
"""

from __future__ import annotations

import torch
import torch.nn.functional as F
from torch import nn

from d_load import CAND_WIDTH, GLOBAL_WIDTH, OBJ_WIDTH, TERRAIN_WIDTH, UNIT_WIDTH


class Block(nn.Module):
    """Pre-norm encoder block: x += attn(LN(x)); x += ff(LN(x))."""

    def __init__(self, width: int, heads: int, ff: int, dropout: float = 0.0):
        super().__init__()
        self.heads = heads
        self.drop = nn.Dropout(dropout)
        self.norm1 = nn.LayerNorm(width)
        self.qkv = nn.Linear(width, 3 * width)
        self.proj = nn.Linear(width, width)
        self.norm2 = nn.LayerNorm(width)
        self.ff1 = nn.Linear(width, ff)
        self.ff2 = nn.Linear(ff, width)

    def forward(self, x: torch.Tensor, mask: torch.Tensor) -> torch.Tensor:
        batch, length, width = x.shape
        q, k, v = self.qkv(self.norm1(x)).view(batch, length, 3, self.heads, width // self.heads).unbind(2)
        attn = F.scaled_dot_product_attention(q.transpose(1, 2), k.transpose(1, 2), v.transpose(1, 2),
                                              attn_mask=mask[:, None, None, :])
        x = x + self.drop(self.proj(attn.transpose(1, 2).reshape(batch, length, width)))
        return x + self.drop(self.ff2(F.relu(self.ff1(self.norm2(x)))))


class DNet(nn.Module):
    def __init__(self, width: int = 64, layers: int = 3, heads: int = 4, ff: int = 128, head: int = 128,
                 terrain: bool = True, dropout: float = 0.0, prior_input: bool = False):
        super().__init__()
        self.config = dict(width=width, layers=layers, heads=heads, ff=ff, head=head, terrain=terrain,
                           dropout=dropout, prior_input=prior_input)
        self.use_terrain = terrain
        # prior_input: both policy heads also read the hand prior's log-probability for their own
        # candidate (the net then learns a correction to the hand policy rather than a replacement).
        self.prior_input = prior_input
        extra = 1 if prior_input else 0
        self.drop = nn.Dropout(dropout)
        self.embed_global = nn.Linear(GLOBAL_WIDTH, width)
        self.embed_unit = nn.Linear(UNIT_WIDTH, width)
        self.embed_obj = nn.Linear(OBJ_WIDTH, width)
        self.embed_terrain = nn.Linear(TERRAIN_WIDTH, width)
        self.blocks = nn.ModuleList(Block(width, heads, ff, dropout) for _ in range(layers))
        self.norm = nn.LayerNorm(width)
        # value: [result logit, obj_diff_norm, root value logit]
        self.value = nn.Sequential(nn.Linear(width, head), nn.ReLU(), nn.Linear(head, 3))
        # unit head: [unit, global] -> logit
        self.unit = nn.Sequential(nn.Linear(2 * width + extra, head), nn.ReLU(), nn.Linear(head, 1))
        # move head: [unit, global, candidate, target enemy, target objective, target ally, 3 has-flags] -> logit
        self.move = nn.Sequential(nn.Linear(5 * width + CAND_WIDTH + 3 + extra, head), nn.ReLU(),
                                  nn.Linear(head, head), nn.ReLU(), nn.Linear(head, 1))

    def trunk(self, b: dict) -> torch.Tensor:
        parts = [self.embed_global(b["glob"])[:, None, :], self.embed_unit(b["units"]), self.embed_obj(b["objs"])]
        masks = [torch.ones_like(b["unit_mask"][:, :1]), b["unit_mask"], b["obj_mask"]]
        if self.use_terrain:
            parts.append(self.embed_terrain(b["terr"]))
            masks.append(b["terr_mask"])
        x, mask = torch.cat(parts, dim=1), torch.cat(masks, dim=1)
        for block in self.blocks:
            x = block(x, mask)
        return self.drop(self.norm(x))

    def forward(self, b: dict):
        """-> value [B,3], unit logits [branches], move logits [edges] (flat, in batch order)."""
        h = self.trunk(b)
        glob = h[:, 0]
        unit_base = 1
        obj_base = 1 + b["units"].shape[1]

        br_dec = b["br_dec"]
        h_unit = h[br_dec, unit_base + b["br_token"]]
        unit_in = [h_unit, glob[br_dec]]
        if self.prior_input:
            unit_in.append(b["br_prior"].clamp(min=1e-6).log()[:, None])
        unit_logit = self.unit(torch.cat(unit_in, dim=-1)).squeeze(-1)

        ed_br = b["ed_br"]
        ed_dec = br_dec[ed_br]
        te, to, ta = b["ed_t"].unbind(-1)
        has = torch.stack([te >= 0, to >= 0, ta >= 0], dim=-1).float()
        h_te = h[ed_dec, unit_base + te.clamp(min=0)] * has[:, 0:1]
        h_to = h[ed_dec, obj_base + to.clamp(min=0)] * has[:, 1:2]
        h_ta = h[ed_dec, unit_base + ta.clamp(min=0)] * has[:, 2:3]
        move_in = [h_unit[ed_br], glob[ed_dec], b["ed_f"], h_te, h_to, h_ta, has]
        if self.prior_input:
            move_in.append(b["ed_prior"].clamp(min=1e-6).log()[:, None])
        return self.value(glob), unit_logit, self.move(torch.cat(move_in, dim=-1)).squeeze(-1)


def segment_log_softmax(x: torch.Tensor, seg: torch.Tensor, count: int) -> torch.Tensor:
    """log_softmax of x within each segment id."""
    top = torch.full((count,), float("-inf"), device=x.device, dtype=x.dtype).scatter_reduce(0, seg, x, "amax")
    z = x - top[seg]
    total = torch.zeros(count, device=x.device, dtype=x.dtype).index_add_(0, seg, z.exp())
    return z - total.log()[seg]


def segment_argmax(x: torch.Tensor, seg: torch.Tensor, pos: torch.Tensor, count: int) -> torch.Tensor:
    """Position (within its segment) of each segment's first maximum; -1 for an empty segment."""
    top = torch.full((count,), float("-inf"), device=x.device, dtype=x.dtype).scatter_reduce(0, seg, x, "amax")
    big = torch.iinfo(torch.int64).max
    cand = torch.where(x >= top[seg], pos, torch.full_like(pos, big))
    first = torch.full((count,), big, device=x.device, dtype=torch.int64).scatter_reduce(0, seg, cand, "amin")
    return torch.where(first == big, torch.full_like(first, -1), first)
