"""Schema v4 loader: per-unit tokens and search decisions (#191 Phase D, step D4).

Reads the `decision` and `terrain` lines of self-play files (docs/tactician-c1-schema.md sec 8)
into one compact shard per file, then serves padded batches. The v3 `row` lines in the same files
are left to load.py.

A shard is a set of flat arrays with offset tables (decisions -> units / objectives / branches,
branches -> edges, games -> terrain pieces). The unit row's 288 rule slots are 0/1 by construction
(asserted here), so they are bit-packed; the rest is float16 on disk and float32 in a batch.

Shards are cached next to the data (`<data>-cache/`) and only missing ones are built, so a run that
is still generating can be re-loaded as it grows.

Usage:
    uv run python d_load.py --data ../data/2026-12-12-v4-gen0
"""

from __future__ import annotations

import argparse
import gzip
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

from load import army_key, held_out_pairings

UNIT_WIDTH = 328
UNIT_BASE = 40
UNIT_BITS = UNIT_WIDTH - UNIT_BASE  # 288 rule slots, bit-packed to 36 bytes
OBJ_WIDTH = 8
TERRAIN_WIDTH = 10
CAND_WIDTH = 34
GLOBAL_WIDTH = 79
DECISION_SCHEMA = 4

# Columns that hold a table coordinate (mirrored by the training augmentation).
UNIT_X, UNIT_Z = 3, 4
OBJ_X, OBJ_Z = 0, 1
TERRAIN_X, TERRAIN_Z = 0, 1
CAND_X, CAND_Z, CAND_HAS_CENTROID = 30, 31, 32


def pairing_key(game: dict) -> tuple[str, ...]:
    """Every army in the game, as one unordered key ("A+B" is a 2v2 side)."""
    names = game["ArmyA"].split("+") + game["ArmyB"].split("+")
    return tuple(sorted(army_key(n) for n in names))


def convert_file(job: tuple[str, str]) -> dict:
    """One jsonl.gz -> one npz shard. Returns the file's check counters."""
    path, out = Path(job[0]), Path(job[1])
    games: dict[str, dict] = {}
    terrain: dict[str, list] = {}
    decisions: list[dict] = []
    checks = dict(decisions=0, no_game=0, bad_width=0, nan=0, unit_out_of_range=0, bad_index=0,
                  held_out=0, non_binary_rule=0)
    with gzip.open(path, "rt") as handle:
        for line in handle:
            item = json.loads(line)
            kind = item.get("Kind")
            if kind == "header":
                if item.get("DecisionSchema") != DECISION_SCHEMA:
                    raise SystemExit(f"{path}: DecisionSchema {item.get('DecisionSchema')} != {DECISION_SCHEMA}")
                widths = (item["UnitWidth"], item["ObjectiveWidth"], item["TerrainWidth"], item["CandidateWidth"])
                if widths != (UNIT_WIDTH, OBJ_WIDTH, TERRAIN_WIDTH, CAND_WIDTH):
                    raise SystemExit(f"{path}: header widths {widths} do not match this loader")
            elif kind == "game":
                games[item["GameId"]] = item
            elif kind == "terrain":
                terrain[item["GameId"]] = item["Pieces"]
            elif kind == "decision":
                decisions.append(item)

    held_out = held_out_pairings()
    game_ids = sorted(games)
    game_index = {g: i for i, g in enumerate(game_ids)}
    game_meta = []
    terr_rows, terr_off = [], [0]
    for gid in game_ids:
        game = games[gid]
        game_meta.append(dict(game_id=gid, seed=game["Seed"], level=game["PointsLevel"], shape=game["Shape"],
                              army_a=game["ArmyA"], army_b=game["ArmyB"], outcome=game["Outcome"],
                              budget=game.get("SearchBudget", "none"), file=path.name))
        pieces = terrain.get(gid, [])
        terr_rows += pieces
        terr_off.append(len(terr_rows))

    dec = dict(g=[], round=[], slot=[], boundary=[], result=[], objdiff=[], hand=[], root=[], cb=[], ce=[],
               iters=[], explored=[])
    feats, units, objs = [], [], []
    unit_off, obj_off, br_off, ed_off = [0], [0], [0], [0]
    br_token, br_prior, br_visits = [], [], []
    ed_f, ed_t, ed_prior, ed_visits, ed_value, ed_closed = [], [], [], [], [], []

    for item in decisions:
        gid = item["GameId"]
        if gid not in game_index:
            checks["no_game"] += 1  # a decision whose game never finished: no label
            continue
        game = games[gid]
        if frozenset(pairing_key(game)) in held_out:
            checks["held_out"] += 1
            continue
        d = item["Decision"]
        u, o, branches = d["Units"], d["Objectives"], d["Branches"]
        if (len(item["Features"]) != GLOBAL_WIDTH or any(len(r) != UNIT_WIDTH for r in u)
                or any(len(r) != OBJ_WIDTH for r in o)
                or any(len(e["F"]) != CAND_WIDTH for b in branches for e in b["Edges"])):
            checks["bad_width"] += 1
            continue
        cb, ce = d["ChosenBranch"], d["ChosenEdge"]
        ok = 0 <= cb < len(branches) and 0 <= ce < len(branches[cb]["Edges"])
        for b in branches:
            ok = ok and 0 <= b["Token"] < len(u)
            for e in b["Edges"]:
                ok = ok and -1 <= e["TE"] < len(u) and -1 <= e["TA"] < len(u) and -1 <= e["TO"] < len(o)
        if not ok:
            checks["bad_index"] += 1
            continue

        dec["g"].append(game_index[gid])
        dec["round"].append(item["Round"])
        dec["slot"].append(item["ActingSlot"])
        dec["boundary"].append(item["Boundary"])
        dec["result"].append(item["Result"])
        dec["objdiff"].append(item["ObjDiffNorm"])
        dec["hand"].append(item.get("HandValue", float("nan")))
        dec["root"].append(d["RootValue"])
        dec["cb"].append(cb)
        dec["ce"].append(ce)
        dec["iters"].append(d["Iterations"])
        # Self-play exploration (plan 11.3): the played edge was sampled, not the most-visited one.
        dec["explored"].append(1 if d.get("Explored", False) else 0)
        feats.append(item["Features"])
        units += u
        unit_off.append(len(units))
        objs += o
        obj_off.append(len(objs))
        for b in branches:
            br_token.append(b["Token"])
            br_prior.append(b["Prior"])
            br_visits.append(b["Visits"])
            for e in b["Edges"]:
                ed_f.append(e["F"])
                ed_t.append((e["TE"], e["TO"], e["TA"]))
                ed_prior.append(e["Prior"])
                ed_visits.append(e["Visits"])
                ed_value.append(e["Value"])
                ed_closed.append(e["Closed"])
            ed_off.append(len(ed_f))
        br_off.append(len(br_token))
        checks["decisions"] += 1

    unit_arr = np.asarray(units, dtype=np.float32).reshape(-1, UNIT_WIDTH)
    rule = unit_arr[:, UNIT_BASE:]
    checks["non_binary_rule"] = int(((rule != 0) & (rule != 1)).sum())
    base = unit_arr[:, :UNIT_BASE]
    checks["nan"] = int(np.isnan(unit_arr).sum() + np.isnan(np.asarray(feats, dtype=np.float32)).sum())
    # Column 39 (living models / 20) is the one documented absolute; everything else is a fraction.
    checks["unit_out_of_range"] = int(((base[:, :39] < -1e-4) | (base[:, :39] > 1 + 1e-4)).sum())

    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = out.with_suffix(".tmp.npz")
    np.savez(
        tmp,
        games=np.asarray(json.dumps(game_meta)),
        terr=np.asarray(terr_rows, dtype=np.float32).reshape(-1, TERRAIN_WIDTH),
        terr_off=np.asarray(terr_off, dtype=np.int64),
        feat=np.asarray(feats, dtype=np.float32).reshape(-1, GLOBAL_WIDTH),
        ubase=base.astype(np.float16),
        ubits=np.packbits(rule.astype(np.uint8), axis=1),
        unit_off=np.asarray(unit_off, dtype=np.int64),
        obj=np.asarray(objs, dtype=np.float16).reshape(-1, OBJ_WIDTH),
        obj_off=np.asarray(obj_off, dtype=np.int64),
        br_off=np.asarray(br_off, dtype=np.int64),
        br_token=np.asarray(br_token, dtype=np.int16),
        br_prior=np.asarray(br_prior, dtype=np.float32),
        br_visits=np.asarray(br_visits, dtype=np.int32),
        ed_off=np.asarray(ed_off, dtype=np.int64),
        ed_f=np.asarray(ed_f, dtype=np.float16).reshape(-1, CAND_WIDTH),
        ed_t=np.asarray(ed_t, dtype=np.int16).reshape(-1, 3),
        ed_prior=np.asarray(ed_prior, dtype=np.float32),
        ed_visits=np.asarray(ed_visits, dtype=np.int32),
        ed_value=np.asarray(ed_value, dtype=np.float32),
        ed_closed=np.asarray(ed_closed, dtype=bool),
        **{f"dec_{k}": np.asarray(v, dtype=np.float32 if k in ("result", "objdiff", "hand", "root") else np.int32)
           for k, v in dec.items()},
    )
    tmp.rename(out)
    return checks


def build_cache(data_dir: Path, workers: int, limit_files: int | None = None) -> list[Path]:
    files = sorted(data_dir.glob("**/selfplay_*.jsonl.gz"))
    if limit_files:
        files = files[:limit_files]
    if not files:
        sys.exit(f"no selfplay_*.jsonl.gz under {data_dir}")
    cache = data_dir.parent / f"{data_dir.name}-cache"
    shards, jobs = [], []
    for path in files:
        shard = cache / path.relative_to(data_dir).with_suffix("").with_suffix(".npz")
        shards.append(shard)
        if not shard.exists() or shard.stat().st_mtime < path.stat().st_mtime:
            jobs.append((str(path), str(shard)))
    if jobs:
        totals: dict[str, int] = {}
        with ProcessPoolExecutor(max_workers=workers) as pool:
            for done, checks in enumerate(pool.map(convert_file, jobs), 1):
                for key, value in checks.items():
                    totals[key] = totals.get(key, 0) + value
                if done % 50 == 0 or done == len(jobs):
                    print(f"  converted {done}/{len(jobs)} files", flush=True)
        print(f"  checks on {len(jobs)} new files: {totals}")
        problems = {k: v for k, v in totals.items() if k != "decisions" and v}
        if problems:
            print(f"  WARNING - non-zero check counters: {problems}")
    return shards


_SHIFT = {  # offset table -> the flat array whose length it indexes
    "unit_off": "ubase", "obj_off": "obj", "br_off": "br_token", "ed_off": "ed_f", "terr_off": "terr",
}


class V4Data:
    """Every shard concatenated in memory, with ragged batch assembly."""

    def __init__(self, shards: list[Path]):
        parts: dict[str, list[np.ndarray]] = {}
        self.games: list[dict] = []
        lengths = {name: 0 for name in _SHIFT.values()}
        for index, shard in enumerate(shards):
            with np.load(shard) as z:
                games = json.loads(str(z["games"]))
                for key in z.files:
                    if key == "games":
                        continue
                    arr = z[key]
                    if key in _SHIFT:
                        arr = arr + lengths[_SHIFT[key]]
                        if index:
                            arr = arr[1:]  # the leading 0 of every later offset table
                    elif key == "dec_g":
                        arr = arr + len(self.games)
                    parts.setdefault(key, []).append(arr)
                if "dec_explored" not in z.files:
                    # A shard cached before exploration existed (generation 0): nothing was sampled.
                    parts.setdefault("dec_explored", []).append(np.zeros(len(z["dec_result"]), np.int32))
                for name in lengths:
                    lengths[name] += len(z[name])
                self.games += games
        for key, arrs in parts.items():
            setattr(self, key, np.concatenate(arrs))
        self.n = len(self.dec_result)
        self.pairings = [pairing_key(dict(ArmyA=g["army_a"], ArmyB=g["army_b"])) for g in self.games]

    @staticmethod
    def _ragged(off: np.ndarray, idx: np.ndarray):
        start = off[idx]
        count = off[idx + 1] - start
        owner = np.repeat(np.arange(len(idx)), count)
        pos = np.arange(int(count.sum())) - np.repeat(np.cumsum(count) - count, count)
        return np.repeat(start, count) + pos, owner, pos, count

    def batch(self, idx: np.ndarray, rng: np.random.Generator | None = None) -> dict[str, np.ndarray]:
        """Padded arrays for decisions `idx`. With `rng`, each decision is mirrored on x and/or z."""
        size = len(idx)
        flip_x = rng.random(size) < 0.5 if rng is not None else np.zeros(size, bool)
        flip_z = rng.random(size) < 0.5 if rng is not None else np.zeros(size, bool)

        flat, owner, pos, count = self._ragged(self.unit_off, idx)
        units = np.zeros((size, int(count.max()), UNIT_WIDTH), np.float32)
        rows = np.concatenate([self.ubase[flat].astype(np.float32),
                               np.unpackbits(self.ubits[flat], axis=1)[:, :UNIT_BITS].astype(np.float32)], axis=1)
        rows[:, UNIT_X] = np.where(flip_x[owner], 1 - rows[:, UNIT_X], rows[:, UNIT_X])
        rows[:, UNIT_Z] = np.where(flip_z[owner], 1 - rows[:, UNIT_Z], rows[:, UNIT_Z])
        units[owner, pos] = rows
        unit_mask = np.zeros(units.shape[:2], bool)
        unit_mask[owner, pos] = True

        flat, owner, pos, count = self._ragged(self.obj_off, idx)
        objs = np.zeros((size, max(int(count.max()), 1), OBJ_WIDTH), np.float32)
        rows = self.obj[flat].astype(np.float32)
        rows[:, OBJ_X] = np.where(flip_x[owner], 1 - rows[:, OBJ_X], rows[:, OBJ_X])
        rows[:, OBJ_Z] = np.where(flip_z[owner], 1 - rows[:, OBJ_Z], rows[:, OBJ_Z])
        objs[owner, pos] = rows
        obj_mask = np.zeros(objs.shape[:2], bool)
        obj_mask[owner, pos] = True

        flat, owner, pos, count = self._ragged(self.terr_off, self.dec_g[idx])
        terr = np.zeros((size, max(int(count.max()), 1), TERRAIN_WIDTH), np.float32)
        rows = self.terr[flat].copy()
        rows[:, TERRAIN_X] = np.where(flip_x[owner], 1 - rows[:, TERRAIN_X], rows[:, TERRAIN_X])
        rows[:, TERRAIN_Z] = np.where(flip_z[owner], 1 - rows[:, TERRAIN_Z], rows[:, TERRAIN_Z])
        terr[owner, pos] = rows
        terr_mask = np.zeros(terr.shape[:2], bool)
        terr_mask[owner, pos] = True

        br_flat, br_dec, br_pos, br_count = self._ragged(self.br_off, idx)
        ed_flat, ed_br, ed_pos, ed_count = self._ragged(self.ed_off, br_flat)
        ed_f = self.ed_f[ed_flat].astype(np.float32)
        ed_dec = br_dec[ed_br]
        has = ed_f[:, CAND_HAS_CENTROID] > 0
        ed_f[:, CAND_X] = np.where(flip_x[ed_dec] & has, 1 - ed_f[:, CAND_X], ed_f[:, CAND_X])
        ed_f[:, CAND_Z] = np.where(flip_z[ed_dec] & has, 1 - ed_f[:, CAND_Z], ed_f[:, CAND_Z])

        return dict(
            glob=self.feat[idx], units=units, unit_mask=unit_mask, objs=objs, obj_mask=obj_mask,
            terr=terr, terr_mask=terr_mask,
            br_dec=br_dec, br_pos=br_pos, br_count=br_count,
            br_token=self.br_token[br_flat].astype(np.int64), br_prior=self.br_prior[br_flat],
            br_visits=self.br_visits[br_flat].astype(np.float32),
            ed_br=ed_br, ed_pos=ed_pos, ed_count=ed_count, ed_f=ed_f,
            ed_t=self.ed_t[ed_flat].astype(np.int64), ed_prior=self.ed_prior[ed_flat],
            ed_visits=self.ed_visits[ed_flat].astype(np.float32), ed_value=self.ed_value[ed_flat],
            result=self.dec_result[idx], objdiff=self.dec_objdiff[idx], root=self.dec_root[idx],
            hand=self.dec_hand[idx], explored=self.dec_explored[idx].astype(bool), cb=self.dec_cb[idx].astype(np.int64), ce=self.dec_ce[idx].astype(np.int64),
        )


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--data", type=Path, required=True)
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--limit-files", type=int, default=None)
    args = parser.parse_args()

    shards = build_cache(args.data, args.workers, args.limit_files)
    data = V4Data(shards)
    branches, edges = len(data.br_token), len(data.ed_prior)
    print(f"{len(shards)} files | {len(data.games)} games | {data.n} decisions | "
          f"{len(data.ubase)} unit rows | {branches} branches | {edges} candidates")
    print(f"  per decision: {len(data.ubase) / data.n:.1f} units, {branches / data.n:.1f} searched units, "
          f"{edges / data.n:.1f} candidates ({(data.ed_visits > 0).mean():.1%} visited)")
    print(f"  result mean {data.dec_result.mean():.4f} | ties {(data.dec_result == 0.5).mean():.1%} | "
          f"distinct pairings {len(set(data.pairings))}")
    levels: dict[str, int] = {}
    for game in data.games:
        levels[game["level"]] = levels.get(game["level"], 0) + 1
    print(f"  games by level: {levels}")


if __name__ == "__main__":
    main()
