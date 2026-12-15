"""Train the Phase D policy + value net on schema v4 decisions and score it against what it would
replace (#191 plan sec 11.6, step D4).

Bars (plan 11.6): value - held-out log-loss beats `StrategistLeafV1` on the same rows; policy -
top-1 agreement with the search's choice beats the hand prior's, on held-out pairings too.

Two evaluation sets from one training run:
  val-game    - whole GAMES held out (by seed hash), same army pairings as training.
  val-pairing - whole army PAIRINGS held out. The campaign's own held-out pairings are never
                exported, so this is the only offline view of the trained-vs-unseen gap.

Baselines are computed on exactly the scored rows: the shipped leaf net on the row's own 79 floats
(raw, without the both-sides symmetrization the engine applies), the hand evaluator's recorded
value, and the hand priors recorded with every branch and edge. Note the hand prior's agreement
with the search is inflated by construction: the search widens in prior order and uses the prior in
PUCT, so it is partly agreeing with itself.

Usage:
    uv run python d_train.py --data ../data/2026-12-12-v4-gen0 --tag d-gen0
    uv run python d_train.py --data ../data/2026-12-12-v4-gen0 --limit-files 20 --epochs 1 --tag smoke
"""

from __future__ import annotations

import argparse
import json
import math
import time
from pathlib import Path

import numpy as np
import torch
import torch.nn.functional as F

from baseline import metrics
from d_load import V4Data, build_cache
from d_model import DNet, segment_argmax, segment_log_softmax
from load import feature_names, val_split

MODELS_DIR = Path(__file__).resolve().parent / "models"
LEAF_PATH = Path(__file__).resolve().parents[2] / "FutureOfDarkGrimness" / "BuiltInAssets" / "StrategistLeafV1.json"
MIN_BRANCH_VISITS = 8  # a branch with fewer visits is not a move-head target (plan 11.3)


def leaf_v1(features: np.ndarray) -> np.ndarray:
    """The shipped leaf net's value for each row of 79 v3 floats (inputs selected by name)."""
    asset = json.loads(LEAF_PATH.read_text())
    names = feature_names()
    x = features[:, [names.index(n) for n in asset["features"]]].astype(np.float64)
    for layer in asset["layers"]:
        x = x @ np.asarray(layer["weight"]).T + np.asarray(layer["bias"])
        if layer["activation"] == "relu":
            x = np.maximum(x, 0)
    return 1 / (1 + np.exp(-x[:, 0]))


def make_splits(data: V4Data, val_fraction: float, holdout_pairings: int, seed: int):
    pairs = sorted(set(data.pairings))
    rng = np.random.default_rng(seed)
    chosen = {pairs[i] for i in rng.choice(len(pairs), size=min(holdout_pairings, len(pairs) - 1), replace=False)}
    game_split = np.array([
        2 if data.pairings[g] in chosen else (1 if val_split(int(game["seed"]), val_fraction) else 0)
        for g, game in enumerate(data.games)])
    split = game_split[data.dec_g]
    return np.flatnonzero(split == 0), np.flatnonzero(split == 1), np.flatnonzero(split == 2), sorted(chosen)


def to_device(batch: dict, device: str) -> dict:
    return {k: torch.from_numpy(np.ascontiguousarray(v)).to(device) for k, v in batch.items()}


def policy_terms(b: dict, unit_logit: torch.Tensor, move_logit: torch.Tensor) -> dict:
    """Per-decision / per-branch cross entropies and top-1 hits, for the net and for the hand prior."""
    size, branches = len(b["result"]), len(b["br_dec"])
    br_dec, ed_br = b["br_dec"], b["ed_br"]

    # Level 1: which unit. Target = visit share over the decision's branches.
    visits = b["br_visits"]
    total = torch.zeros(size, device=visits.device).index_add_(0, br_dec, visits)
    target = visits / total.clamp(min=1)[br_dec]
    unit_ok = (b["br_count"] >= 2) & (total > 0)
    # Where self-play SAMPLED the played edge (plan 11.3) "what was played" is not the search's
    # answer: those decisions keep their visit-share targets and drop out of everything hard.
    played = ~b["explored"]
    net_lp = segment_log_softmax(unit_logit, br_dec, size)
    unit_lp_net = net_lp
    hand_lp = segment_log_softmax(b["br_prior"].clamp(min=1e-6).log(), br_dec, size)
    zero = torch.zeros(size, device=visits.device)
    unit_ce = zero.index_add(0, br_dec, -target * net_lp)
    unit_ce_hand = zero.index_add(0, br_dec, -target * hand_lp)
    unit_hit = segment_argmax(unit_logit, br_dec, b["br_pos"], size) == b["cb"]
    unit_hit_hand = segment_argmax(b["br_prior"], br_dec, b["br_pos"], size) == b["cb"]
    # The plan's integration (11.5) is a 50/50 mix of the two distributions; score that too.
    half = math.log(0.5)
    unit_hit_blend = segment_argmax(torch.logaddexp(net_lp + half, hand_lp + half), br_dec, b["br_pos"],
                                    size) == b["cb"]

    # Level 2: which move for a unit. Target = visit share over the branch's edges.
    e_visits = b["ed_visits"]
    e_total = torch.zeros(branches, device=visits.device).index_add_(0, ed_br, e_visits)
    e_target = e_visits / e_total.clamp(min=1)[ed_br]
    move_ok = (b["ed_count"] >= 2) & (e_total > 0) & (visits >= MIN_BRANCH_VISITS)
    net_lp = segment_log_softmax(move_logit, ed_br, branches)
    hand_lp = segment_log_softmax(b["ed_prior"].clamp(min=1e-6).log(), ed_br, branches)
    zero = torch.zeros(branches, device=visits.device)
    move_ce = zero.index_add(0, ed_br, -e_target * net_lp)
    move_ce_hand = zero.index_add(0, ed_br, -e_target * hand_lp)
    # Top-1 is scored inside the branch the search actually played.
    is_chosen = (b["br_pos"] == b["cb"][br_dec]) & (b["ed_count"] >= 2) & played[br_dec]
    move_hit = segment_argmax(move_logit, ed_br, b["ed_pos"], branches) == b["ce"][br_dec]
    move_hit_hand = segment_argmax(b["ed_prior"], ed_br, b["ed_pos"], branches) == b["ce"][br_dec]
    move_hit_blend = segment_argmax(torch.logaddexp(net_lp + half, hand_lp + half), ed_br, b["ed_pos"],
                                    branches) == b["ce"][br_dec]

    # Hard targets: -log p(the edge the search played), at both levels.
    chosen_branch = b["br_pos"] == b["cb"][br_dec]
    unit_nll = torch.zeros(size, device=visits.device).index_add(0, br_dec, -unit_lp_net * chosen_branch)
    chosen_edge = chosen_branch[ed_br] & (b["ed_pos"] == b["ce"][br_dec][ed_br])
    move_nll = torch.zeros(branches, device=visits.device).index_add(0, ed_br, -net_lp * chosen_edge)
    return dict(unit_nll=unit_nll, move_nll=move_nll, unit_ok=unit_ok, unit_hard=unit_ok & played, unit_ce=unit_ce, unit_ce_hand=unit_ce_hand, unit_hit=unit_hit,
                unit_hit_hand=unit_hit_hand, move_ok=move_ok, move_ce=move_ce, move_ce_hand=move_ce_hand,
                is_chosen=is_chosen, move_hit=move_hit, move_hit_hand=move_hit_hand,
                unit_hit_blend=unit_hit_blend, move_hit_blend=move_hit_blend)


def loss_fn(b: dict, out, weights: dict):
    value, unit_logit, move_logit = out
    terms = policy_terms(b, unit_logit, move_logit)
    l_result = F.binary_cross_entropy_with_logits(value[:, 0], b["result"])
    l_obj = F.mse_loss(value[:, 1], b["objdiff"])
    l_root = F.mse_loss(torch.sigmoid(value[:, 2]), b["root"])
    l_unit = terms["unit_ce"][terms["unit_ok"]].mean()
    l_move = terms["move_ce"][terms["move_ok"]].mean()
    if weights["hard"] > 0:
        l_unit = l_unit + weights["hard"] * terms["unit_nll"][terms["unit_hard"]].mean()
        l_move = l_move + weights["hard"] * terms["move_nll"][terms["is_chosen"]].mean()
    total = (weights["result"] * l_result + weights["obj"] * l_obj + weights["root"] * l_root
             + weights["unit"] * l_unit + weights["move"] * l_move)
    return total, dict(result=l_result, unit=l_unit, move=l_move)


@torch.no_grad()
def evaluate(net: DNet, data: V4Data, idx: np.ndarray, device: str, batch_size: int) -> dict:
    net.eval()
    keep: dict[str, list] = {}
    for start in range(0, len(idx), batch_size):
        b = to_device(data.batch(idx[start:start + batch_size]), device)
        value, unit_logit, move_logit = net(b)
        t = policy_terms(b, unit_logit, move_logit)
        chosen_dec = b["br_dec"][t["is_chosen"]]
        rows = dict(
            pred=torch.sigmoid(value[:, 0]),
            unit_ok=t["unit_ok"], unit_hard=t["unit_hard"], unit_ce=t["unit_ce"], unit_ce_hand=t["unit_ce_hand"],
            unit_hit=t["unit_hit"], unit_hit_hand=t["unit_hit_hand"], unit_hit_blend=t["unit_hit_blend"],
            move_hit_blend=t["move_hit_blend"][t["is_chosen"]],
            move_ce=t["move_ce"][t["move_ok"]], move_ce_hand=t["move_ce_hand"][t["move_ok"]],
            move_hit=t["move_hit"][t["is_chosen"]], move_hit_hand=t["move_hit_hand"][t["is_chosen"]],
            # both levels right, over decisions that had a real choice at both
            move_dec=chosen_dec + start,
        )
        for key, tensor in rows.items():
            keep.setdefault(key, []).append(tensor.float().cpu().numpy() if key != "move_dec"
                                            else tensor.cpu().numpy())
    r = {k: np.concatenate(v) for k, v in keep.items()}

    label = data.dec_result[idx].astype(np.float64)
    out = dict(
        n=int(len(idx)),
        value=dict(net=metrics(r["pred"].astype(np.float64), label),
                   leaf_v1=metrics(leaf_v1(data.feat[idx]), label),
                   hand=metrics(data.dec_hand[idx].astype(np.float64), label),
                   constant=metrics(np.full_like(label, label.mean()), label)),
    )
    by_round = {}
    rounds = data.dec_round[idx]
    for value in sorted(set(rounds.tolist())):
        m = rounds == value
        by_round[str(value)] = dict(net=metrics(r["pred"][m].astype(np.float64), label[m]),
                                    leaf_v1=metrics(leaf_v1(data.feat[idx][m]), label[m]))
    out["value_by_round"] = by_round

    ok, hard = r["unit_ok"] > 0, r["unit_hard"] > 0
    unit_hit, unit_hit_hand = r["unit_hit"] > 0, r["unit_hit_hand"] > 0
    out["unit"] = dict(n=int(hard.sum()), top1_net=float(unit_hit[hard].mean()),
                       top1_hand=float(unit_hit_hand[hard].mean()), top1_blend=float((r["unit_hit_blend"] > 0)[hard].mean()),
                       ce_net=float(r["unit_ce"][ok].mean()), ce_hand=float(r["unit_ce_hand"][ok].mean()))
    out["move"] = dict(n_top1=int(len(r["move_hit"])), top1_net=float(r["move_hit"].mean()),
                       top1_hand=float(r["move_hit_hand"].mean()), top1_blend=float(r["move_hit_blend"].mean()),
                       n_ce=int(len(r["move_ce"])),
                       ce_net=float(r["move_ce"].mean()), ce_hand=float(r["move_ce_hand"].mean()))
    # Joint: the unit AND its move both match the search, over decisions with a choice at both levels.
    dec = r["move_dec"]
    both = hard[dec]
    out["joint"] = dict(n=int(both.sum()),
                        top1_net=float((unit_hit[dec] & (r["move_hit"] > 0))[both].mean()),
                        top1_hand=float((unit_hit_hand[dec] & (r["move_hit_hand"] > 0))[both].mean()),
                        top1_blend=float(((r["unit_hit_blend"] > 0)[dec] & (r["move_hit_blend"] > 0))[both].mean()))
    return out


def show(name: str, rep: dict) -> None:
    v = rep["value"]
    print(f"\n=== {name} ({rep['n']} decisions) ===")
    for key in ("net", "leaf_v1", "hand", "constant"):
        m = v[key]
        print(f"  value {key:<9} logloss {m['logloss']:.4f}  brier {m['brier']:.4f}  auc {m['auc']:.4f}")
    print("  value log-loss by round (net / leaf v1): " + "  ".join(
        f"r{k} {m['net']['logloss']:.3f}/{m['leaf_v1']['logloss']:.3f}" for k, m in rep["value_by_round"].items()))
    u, mv, j = rep["unit"], rep["move"], rep["joint"]
    print(f"  unit  top-1 net {u['top1_net']:.3f} / 50-50 mix {u['top1_blend']:.3f} vs hand {u['top1_hand']:.3f} | "
          f"cross-entropy {u['ce_net']:.3f} vs {u['ce_hand']:.3f}  (n {u['n']})")
    print(f"  move  top-1 net {mv['top1_net']:.3f} / 50-50 mix {mv['top1_blend']:.3f} vs hand {mv['top1_hand']:.3f} | "
          f"cross-entropy {mv['ce_net']:.3f} vs {mv['ce_hand']:.3f}  (n {mv['n_top1']})")
    print(f"  both  top-1 net {j['top1_net']:.3f} / 50-50 mix {j['top1_blend']:.3f} vs hand {j['top1_hand']:.3f}  (n {j['n']})")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--tag", default="d-gen0")
    parser.add_argument("--epochs", type=int, default=6)
    parser.add_argument("--batch", type=int, default=256)
    parser.add_argument("--lr", type=float, default=1e-3)
    parser.add_argument("--weight-decay", type=float, default=1e-2)
    parser.add_argument("--width", type=int, default=64)
    parser.add_argument("--layers", type=int, default=3)
    parser.add_argument("--heads", type=int, default=4)
    parser.add_argument("--ff", type=int, default=128)
    parser.add_argument("--head", type=int, default=128)
    parser.add_argument("--no-terrain", action="store_true")
    parser.add_argument("--dropout", type=float, default=0.1)
    parser.add_argument("--no-prior-input", dest="prior_input", action="store_false",
                        help="do NOT feed each candidate's hand log-prior to the policy heads (fork F6, plan 11.7: "
                             "the default is a net that learns a correction to the hand policy)")
    parser.add_argument("--hard-weight", type=float, default=1.0,
                        help="extra loss on the played edge itself (visit shares are flat; ties are common)")
    parser.add_argument("--value-weight", type=float, default=1.0, help="weight of the game-result loss")
    parser.add_argument("--no-mirror", action="store_true", help="turn the x/z mirroring augmentation off")
    parser.add_argument("--val-fraction", type=float, default=0.1)
    parser.add_argument("--holdout-pairings", type=int, default=3)
    parser.add_argument("--seed", type=int, default=191)
    parser.add_argument("--threads", type=int, default=4)
    parser.add_argument("--workers", type=int, default=6, help="processes for building missing shards")
    parser.add_argument("--limit-files", type=int, default=None)
    parser.add_argument("--keep-boundary", action="store_true",
                        help="keep activation_frac / acting_side_is_first (global columns 5, 6). Default: zeroed, "
                             "because a node inside a search has no boundary to read them from (TokenNetBoard)")
    parser.add_argument("--train-fraction", type=float, default=1.0,
                        help="train on this share of the training games (validation sets unchanged): data-size curve")
    parser.add_argument("--cpu", action="store_true")
    args = parser.parse_args()

    torch.set_num_threads(args.threads)
    torch.manual_seed(args.seed)
    device = "cpu" if args.cpu or not torch.cuda.is_available() else "cuda"

    data = V4Data(build_cache(args.data, args.workers, args.limit_files))
    zero_globals = [] if args.keep_boundary else [5, 6]
    if zero_globals:
        data.feat = data.feat.copy()
        data.feat[:, zero_globals] = 0.0
    train, val, held, held_pairs = make_splits(data, args.val_fraction, args.holdout_pairings, args.seed)
    if args.train_fraction < 1.0:
        train_games = np.unique(data.dec_g[train])
        keep = np.random.default_rng(args.seed + 1).permutation(train_games)[:int(len(train_games) * args.train_fraction)]
        train = train[np.isin(data.dec_g[train], keep)]
        print(f"  train fraction {args.train_fraction}: {len(keep)} of {len(train_games)} training games")
    print(f"{len(data.games)} games, {data.n} decisions | train {len(train)} | val-game {len(val)} | "
          f"val-pairing {len(held)}")
    print("  held-out pairings: " + "; ".join(" + ".join(p) for p in held_pairs))

    net = DNet(args.width, args.layers, args.heads, args.ff, args.head, terrain=not args.no_terrain, dropout=args.dropout,
               prior_input=args.prior_input).to(device)
    params = sum(p.numel() for p in net.parameters())
    print(f"  net: {net.config}, {params:,} weights, device {device}")
    opt = torch.optim.AdamW(net.parameters(), lr=args.lr, weight_decay=args.weight_decay)
    steps = args.epochs * math.ceil(len(train) / args.batch)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, max_lr=args.lr, total_steps=steps, pct_start=0.05)
    weights = dict(hard=args.hard_weight, result=args.value_weight, obj=0.2, root=0.5, unit=1.0, move=1.0)
    rng = np.random.default_rng(args.seed)

    MODELS_DIR.mkdir(exist_ok=True)
    history = []
    for epoch in range(args.epochs):
        net.train()
        started = time.time()
        order = rng.permutation(train)
        sums, count = {}, 0
        for start in range(0, len(order), args.batch):
            idx = np.sort(order[start:start + args.batch])
            b = to_device(data.batch(idx, None if args.no_mirror else rng), device)
            total, parts = loss_fn(b, net(b), weights)
            opt.zero_grad(set_to_none=True)
            total.backward()
            torch.nn.utils.clip_grad_norm_(net.parameters(), 1.0)
            opt.step()
            sched.step()
            for key, value in parts.items():
                sums[key] = sums.get(key, 0.0) + float(value.detach())
            count += 1
        rep = evaluate(net, data, val, device, 1024)
        line = (f"epoch {epoch + 1}/{args.epochs} ({time.time() - started:.0f}s) train "
                + " ".join(f"{k} {v / count:.4f}" for k, v in sums.items())
                + f" | val logloss {rep['value']['net']['logloss']:.4f} unit top-1 {rep['unit']['top1_net']:.3f} "
                  f"move top-1 {rep['move']['top1_net']:.3f}")
        print(line, flush=True)
        history.append(dict(epoch=epoch + 1, train={k: v / count for k, v in sums.items()},
                            val_logloss=rep["value"]["net"]["logloss"], val_unit_top1=rep["unit"]["top1_net"],
                            val_move_top1=rep["move"]["top1_net"]))
        torch.save(dict(config=net.config, state=net.state_dict(), zero_globals=zero_globals), MODELS_DIR / f"{args.tag}.pt")

    reports = {"val-game": evaluate(net, data, val, device, 1024)}
    if len(held):
        reports["val-pairing"] = evaluate(net, data, held, device, 1024)
    for name, rep in reports.items():
        show(name, rep)
    (MODELS_DIR / f"{args.tag}-report.json").write_text(json.dumps(dict(
        args={k: str(v) for k, v in vars(args).items()}, config=net.config, weights=params,
        games=len(data.games), decisions=data.n, train=len(train), held_out_pairings=held_pairs,
        history=history, reports=reports), indent=2))
    print(f"\nsaved {MODELS_DIR / args.tag}.pt and {args.tag}-report.json")


if __name__ == "__main__":
    main()
