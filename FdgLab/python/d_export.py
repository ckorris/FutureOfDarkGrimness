"""Export a trained Phase D net for the C# forward pass, with parity cases (#191 plan sec 11.4, step D5).

Writes one JSON: the net's config, every tensor of its state dict (name -> shape + flat row-major
data), and optionally a handful of recorded decisions with what torch computed for them, so the C#
parity test needs no python.

Usage:
    uv run python d_export.py --model models/d-gen0-d.pt --out models/d-gen0-d-weights.json
    uv run python d_export.py --model models/d-fixture.pt --data ../data/2026-12-12-v4-gen0 --limit-files 4 \
        --cases 8 --out ../../FutureOfDarkGrimness/Tests/Fixtures/token-net-parity.json
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import numpy as np
import torch

from d_load import DECISION_SCHEMA, V4Data, build_cache
from d_model import DNet
from d_train import to_device


def floats(array) -> list:
    return [float(f"{v:.9g}") for v in np.asarray(array, dtype=np.float32).ravel()]


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--model", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--data", type=Path, default=None, help="self-play directory to draw parity cases from")
    parser.add_argument("--limit-files", type=int, default=4)
    parser.add_argument("--cases", type=int, default=0)
    args = parser.parse_args()

    saved = torch.load(args.model, map_location="cpu")
    net = DNet(**saved["config"])
    net.load_state_dict(saved["state"])
    net.eval()

    payload = dict(
        schema=DECISION_SCHEMA,
        note="Linear weights are [out][in] row-major; qkv rows are q, k, v; LayerNorm eps 1e-5; "
             "token order global, units, objectives, terrain",
        config=saved["config"],
        zero_globals=saved.get("zero_globals", []),
        tensors={name: dict(shape=list(t.shape), data=floats(t.numpy())) for name, t in saved["state"].items()},
    )

    if args.cases:
        data = V4Data(build_cache(args.data, 4, args.limit_files))
        picks = np.random.default_rng(191).choice(data.n, size=args.cases, replace=False)
        cases = []
        for i in picks:
            b = data.batch(np.array([i]))
            with torch.no_grad():
                value, unit_logit, move_logit = net(to_device(b, "cpu"))
            branches, edge = [], 0
            for k in range(len(b["br_token"])):
                edges = []
                for _ in range(int(b["ed_count"][k])):
                    te, to, ta = (int(x) for x in b["ed_t"][edge])
                    edges.append(dict(f=floats(b["ed_f"][edge]), te=te, to=to, ta=ta,
                                      prior=float(f"{b['ed_prior'][edge]:.9g}"),
                                      logit=float(move_logit[edge])))
                    edge += 1
                branches.append(dict(token=int(b["br_token"][k]), prior=float(f"{b['br_prior'][k]:.9g}"),
                                     logit=float(unit_logit[k]), edges=edges))
            cases.append(dict(
                glob=floats(b["glob"][0]),
                units=[floats(r) for r in b["units"][0]],
                objs=[floats(r) for r in b["objs"][0][b["obj_mask"][0]]],
                terrain=[floats(r) for r in b["terr"][0][b["terr_mask"][0]]],
                branches=branches,
                value=[float(v) for v in value[0]],
            ))
        payload["cases"] = cases

    args.out.write_text(json.dumps(payload, separators=(",", ":")))
    count = sum(int(np.prod(t["shape"])) for t in payload["tensors"].values())
    print(f"wrote {args.out} ({args.out.stat().st_size / 1e3:.0f} KB): {count:,} weights, "
          f"{len(payload.get('cases', []))} parity cases")


if __name__ == "__main__":
    main()
