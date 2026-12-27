#!/usr/bin/env python3
"""Play-by-play digest of a recorded game, for reading decisions (#474 review).

Input is the JSON-lines export of a replay:
    FdgRaylib --replay game.fdgreplay --export game.jsonl
    python3 FdgLab/tools/replay_digest.py game.jsonl [--mark "Army Name" | --mark-slot N] [--brief]

One line per activation: who, what it did, where it went relative to the objectives and the nearest enemy, and
what the attack did. One block per round end: who holds each marker and which units stand on it. --mark names the
side under review (its lines are tagged '>>'); --brief prints only the round blocks.

It rebuilds table state from the first snapshot that has units and then applies every store update in order, so
positions, wounds and tokens are what the engine had at each point - no rule is re-derived here except "within 3in
of a marker", which is only a reading aid (the log's own reconcile lines say who actually holds it). Distances are
base edge to base edge / marker centre to base edge, with every base taken as a circle of its bounding radius, so
they are approximate for rectangular bases.
"""
import json
import math
import sys
from collections import defaultdict

SEIZE_INCHES = 3.0


def pos_of(j):
    p = j.get("Position2D") or j
    return (float(p["X"]), float(p["Y"]))


def dist(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


class Table:
    def __init__(self, save):
        self.type_name = {i: t["TypeId"] for i, t in enumerate(save["TypeMap"])}
        self.type_id = {v: k for k, v in self.type_name.items()}
        self.store = defaultdict(dict)  # type name -> index -> parsed json
        for e in save["Entries"]:
            r = e["DataReference"]
            self.store[self.type_name[r["TypeID"]["ID"]]][r["Index"]] = json.loads(e["JsonValue"])
        self.players = {}  # player guid -> (slot, name)
        for s in self.store["playerSlot"].values():
            if s.get("IsFilled"):
                self.players[s["PlayerID"]["ID"]] = (s["SlotID"], s["Name"])

    def apply(self, ref, js):
        t = self.type_name.get(ref["TypeID"]["ID"])
        if t is not None:
            self.store[t][ref["Index"]] = json.loads(js)

    # --- units ---------------------------------------------------------------------------------------------
    def units(self):
        return self.store["unit"]

    def unit_by_guid(self, guid):
        for i, u in self.units().items():
            if u["ID"]["ID"] == guid:
                return i
        return None

    def label(self, i):
        u = self.units()[i]
        return "%s#%d" % (u["Name"], i)

    def owner(self, i):
        return self.units()[i]["PlayerID"]["ID"]

    def tokens(self, i):
        toks = (self.units()[i].get("_tokens") or {}).get("_tokens") or []
        out = []
        for t in toks:
            tid = (t.get("Type") or {}).get("Id")
            if tid and tid != "RuleGrant":
                out.append(tid)
        return out

    def models(self, i):
        """(position, remaining wounds, total wounds) for every model still alive."""
        out = []
        for b in self.units()[i]["ModelBindings"]:
            m = self.store["model"].get(b["Index"])
            if m is None:
                continue
            w = self.store["float"].get(m["RemainingWoundsBinding"]["Index"])
            w = float(w) if w is not None else float(m.get("TotalWounds", 1))
            if w <= 0:
                continue
            p = self.store["position"].get(m["PositionBinding"]["Index"])
            if p is None:
                continue
            shape = m.get("BaseShape") or {}
            rad = float(shape.get("BoundingRadiusInches") or shape.get("RadiusInches") or 0.5)
            out.append((pos_of(p), w, float(m.get("TotalWounds", 1)), rad))
        return out

    def total_models(self, i):
        return len(self.units()[i]["ModelBindings"])

    def on_table(self, i):
        toks = self.tokens(i)
        return bool(self.models(i)) and not any(t in ("InReserve", "Embarked") for t in toks)

    def centroid(self, i):
        ms = self.models(i)
        if not ms:
            return None
        return (sum(m[0][0] for m in ms) / len(ms), sum(m[0][1] for m in ms) / len(ms))

    def gap(self, i, j):
        """Smallest base-to-base distance between two units (bases taken as circles of their bounding radius)."""
        a, b = self.models(i), self.models(j)
        if not a or not b:
            return None
        return max(0.0, min(dist(x[0], y[0]) - x[3] - y[3] for x in a for y in b))

    def nearest_enemy(self, i):
        best = None
        for j in self.units():
            if self.owner(j) == self.owner(i) or not self.on_table(j):
                continue
            g = self.gap(i, j)
            if g is not None and (best is None or g < best[0]):
                best = (g, j)
        return best

    # --- objectives ----------------------------------------------------------------------------------------
    def objectives(self):
        out = []
        for k in sorted(self.store["objective"]):
            o = self.store["objective"][k]
            owner = self.store["playerId"].get(o["OwnerIDBinding"]["Index"], {}).get("ID")
            out.append((k + 1, pos_of(o["Position"]), owner))
        return out

    def obj_gap(self, i, opos):
        ms = self.models(i)
        return max(0.0, min(dist(m[0], opos) - m[3] for m in ms)) if ms else None

    def nearest_obj(self, i):
        best = None
        for n, p, _ in self.objectives():
            g = self.obj_gap(i, p)
            if g is not None and (best is None or g < best[0]):
                best = (g, n)
        return best


def main():
    args = sys.argv[1:]
    if not args:
        print(__doc__)
        return 2
    path = args[0]
    mark = args[args.index("--mark") + 1] if "--mark" in args else None
    mark_slot = int(args[args.index("--mark-slot") + 1]) if "--mark-slot" in args else None
    brief = "--brief" in args
    as_json = "--json" in args  # one JSON object per activation / round end, for counting across games
    records = []

    rows = [json.loads(l) for l in open(path)]
    header, rows = rows[0], rows[1:]
    table = None
    pending = {}  # task id -> request row
    rnd = 0
    act = None  # current activation record
    act_no = 0
    out = []

    def side(pid):
        slot, name = table.players.get(pid, (-1, "?"))
        return slot, name

    def is_marked(pid):
        slot, name = side(pid)
        if mark_slot is not None:
            return slot == mark_slot
        return mark is not None and name.startswith(mark)

    def short_side(pid):
        slot, name = side(pid)
        return name.split(" (slot")[0]

    def state(i):
        c = table.centroid(i)
        no = table.nearest_obj(i)
        ne = table.nearest_enemy(i)
        return {"c": c, "n": len(table.models(i)), "obj": no, "enemy": ne,
                "w": sum(m[1] for m in table.models(i))}

    def close_activation():
        nonlocal act
        if act is None:
            return
        i = act["unit"]
        before, after = act["before"], state(i)
        tag = ">>" if is_marked(table.owner(i)) else "  "
        bits = []
        acts = [a for a in act["actions"]]
        moved = 0.0
        if before["c"] and after["c"]:
            moved = dist(before["c"], after["c"])
        head = "%s R%d.%02d %-13s %-26s %d/%d" % (tag, rnd, act["no"], short_side(table.owner(i))[:13],
                                                table.label(i)[:26], before["n"], table.total_models(i))
        if act["offered"] is not None:
            bits.append("did " + ("+".join(acts) if acts else "nothing"))
            unused = [o for o in act["offered"] if o not in acts and o != "Pass"]
            if unused and ("Pass" in acts or not acts):
                bits.append("(could: " + ",".join(unused) + ")")
        if moved > 0.3 and before["c"] and after["c"]:
            bits.append("moved %.1f\" (%.0f,%.0f)->(%.0f,%.0f)" % (moved, before["c"][0], before["c"][1],
                                                                   after["c"][0], after["c"][1]))
        elif before["c"]:
            bits.append("at (%.0f,%.0f)" % before["c"])
        if before["obj"] and after["obj"]:
            b, a = before["obj"], after["obj"]
            fb = "%.1f" % b[0] if b[0] < 6 else "%.0f" % b[0]
            fa = "%.1f" % a[0] if a[0] < 6 else "%.0f" % a[0]
            if b[1] == a[1]:
                bits.append("O%d %s\"->%s\"" % (a[1], fb, fa))
            else:
                bits.append("O%d %s\" -> O%d %s\"" % (b[1], fb, a[1], fa))
        if before["enemy"] and after["enemy"]:
            bits.append("enemy %.0f\"->%.0f\" (%s)" % (before["enemy"][0], after["enemy"][0],
                                                       table.label(after["enemy"][1])))
        for tgt, t0 in act["targets"].items():
            n1 = len(table.models(tgt))
            w1 = sum(m[1] for m in table.models(tgt))
            if t0["how"] == "shot":
                where = " @%.0f\"" % t0["d"] if t0.get("d") is not None else ""
            else:
                where = " from %.0f\"" % t0["d0"] if t0.get("d0") is not None else ""
            bits.append("%s %s%s: %d->%d models, %.0f wounds" % (t0["how"], table.label(tgt), where, t0["n"], n1,
                                                                t0["w"] - w1))
        if after["n"] < before["n"] or after["w"] < before["w"]:
            bits.append("took %.0f wounds, now %d models" % (before["w"] - after["w"], after["n"]))
        bits.extend(act["notes"])
        toks = [t for t in table.tokens(i) if t in ("Shaken", "Fatigued", "Routed")]
        if not after["n"]:
            bits.append("DESTROYED")
        elif toks:
            bits.append("[" + ",".join(toks) + "]")
        if not brief:
            out.append(head + "  " + "; ".join(bits))
        u = table.units()[i]
        records.append({
            "kind": "act", "round": rnd, "no": act["no"], "slot": side(table.owner(i))[0],
            "marked": is_marked(table.owner(i)), "unit": table.label(i), "pts": u.get("PointCost", 0),
            "actions": acts, "offered": act["offered"], "moved": round(moved, 2),
            "models_before": before["n"], "models_after": after["n"], "models_total": table.total_models(i),
            "wounds_taken": before["w"] - after["w"],
            "obj_before": before["obj"], "obj_after": after["obj"],
            "enemy_before": before["enemy"][0] if before["enemy"] else None,
            "enemy_after": after["enemy"][0] if after["enemy"] else None,
            "targets": [{"how": t0["how"], "unit": table.label(t), "pts": table.units()[t].get("PointCost", 0),
                         "dist": t0.get("d"), "origin_dist": t0.get("d0"),
                         "models_before": t0["n"], "models_after": len(table.models(t)),
                         "wounds": t0["w"] - sum(m[1] for m in table.models(t))}
                        for t, t0 in act["targets"].items()],
            "notes": act["notes"], "tokens": table.tokens(i)})
        act = None

    def round_block(title):
        out.append("--- %s ---" % title)
        for n, p, owner in table.objectives():
            near = defaultdict(list)
            for i in table.units():
                if not table.on_table(i):
                    continue
                g = table.obj_gap(i, p)
                if g is not None and g <= SEIZE_INCHES + 0.25:
                    k = sum(1 for m in table.models(i) if dist(m[0], p) - m[3] <= SEIZE_INCHES + 0.25)
                    sh = "S" if "Shaken" in table.tokens(i) else ""
                    near[short_side(table.owner(i))].append("%s(%d%s)" % (table.label(i), k, sh))
            who = short_side(owner) if owner and owner in table.players else "neutral"
            desc = "; ".join("%s: %s" % (k, ", ".join(v)) for k, v in near.items()) or "nobody near"
            out.append("    O%d (%.0f,%.0f) held by %-14s | %s" % (n, p[0], p[1], who, desc))
        for pid, (slot, name) in sorted(table.players.items(), key=lambda kv: kv[1][0]):
            us = [i for i in table.units() if table.owner(i) == pid]
            alive = [i for i in us if table.models(i)]
            pts = sum(table.units()[i].get("PointCost", 0) for i in alive)
            held = sum(1 for _, _, o in table.objectives() if o == pid)
            out.append("    %s%-28s holds %d | units %d/%d alive (%d pts), models %d" % (
                ">>" if is_marked(pid) else "  ", name, held, len(alive), len(us), pts,
                sum(len(table.models(i)) for i in alive)))
            records.append({"kind": "round", "title": title, "round": rnd, "slot": slot,
                            "marked": is_marked(pid), "held": held, "units_alive": len(alive),
                            "units": len(us), "pts_alive": pts,
                            "models": {table.label(i): len(table.models(i)) for i in us}})

    for r in rows:
        k = r["Kind"]
        if k == "Snapshot":
            if table is None:
                t = Table(json.loads(r["SaveJson"]))
                if t.units():
                    table = t
            continue
        if table is None:
            continue
        if k in ("StoreUpdate", "StoreAdd"):
            table.apply(r["Ref"], r["Json"])
        elif k == "Request":
            pending[r["TaskId"]["ID"]] = r
        elif k == "Reply":
            req = pending.pop(r["TaskId"]["ID"], None)
            if req is None:
                continue
            rt = req["RequestType"].split(".")[-1]
            rj = json.loads(req["RequestJson"]) if "RequestJson" in req else {}
            if rt == "ChooseUnitToActivateRequest":
                close_activation()
                rep = json.loads(r["ReplyJson"])
                idx = (rep.get("Value") or rep).get("Index") if isinstance(rep, dict) else None
                if idx is not None and idx in table.units():
                    act_no += 1
                    act = {"unit": idx, "no": act_no, "before": state(idx), "actions": [], "offered": None,
                           "targets": {}, "notes": [],
                           # base-to-base gap to every enemy when the activation began: a charge is "from"
                           # this distance (the engine's charge-origin distance), whatever the move did after
                           "gaps0": {j: table.gap(idx, j) for j in table.units()
                                     if table.owner(j) != table.owner(idx) and table.on_table(j)}}
            elif rt == "ChooseActionRequest" and act is not None:
                rep = json.loads(r["ReplyJson"])
                choice = rep if isinstance(rep, str) else (rep.get("Value") if isinstance(rep, dict) else None)
                opts = (rj.get("ValidOptions") or {}).get("$values") or []
                if act["offered"] is None:
                    act["offered"] = list(opts)
                if isinstance(choice, str):
                    act["actions"].append(choice)
            elif rt in ("ChooseRangedAttackRequest", "ChooseMeleeDefenderRequest") and act is not None:
                rep = json.loads(r["ReplyJson"])
                v = rep.get("Value") if isinstance(rep, dict) and "Value" in rep else rep
                ref = None
                if isinstance(v, dict):
                    ref = v.get("TargetUnit") or v.get("Target") or (v if "Index" in v else None)
                if isinstance(ref, dict) and "Index" in ref and ref["Index"] in table.units():
                    tgt = ref["Index"]
                    if tgt not in act["targets"]:
                        act["targets"][tgt] = {"how": "shot" if rt.startswith("ChooseRanged") else "fought",
                                               "n": len(table.models(tgt)),
                                               "w": sum(m[1] for m in table.models(tgt)),
                                               "d": table.gap(act["unit"], tgt),
                                               "d0": act["gaps0"].get(tgt)}
        elif k == "Log":
            line = r["Line"].strip()
            if line.startswith("Round ") and line[6:].isdigit():
                close_activation()
                if rnd == 0:
                    round_block("after deployment")
                rnd = int(line[6:])
                act_no = 0
                out.append("")
                out.append("=== ROUND %d ===" % rnd)
            elif line.startswith("Reconciling objectives"):
                close_activation()
            elif line.startswith("Entered ReconcileNewRoundStage") and rnd > 0:
                round_block("end of round %d" % rnd)
            elif act is not None and (line.startswith("Melee result:") or line.startswith("Morale test")
                                      or "Routs" in line or "routed" in line.lower() or "is Shaken" in line
                                      or line.startswith("No actions available") and "Pass" not in act["actions"]
                                      and not act["actions"]):
                act["notes"].append(line[:150])
            elif "wins!" in line or line.startswith("The game is a") or "tie" in line.lower() and "Tie between" not in line:
                out.append("RESULT: " + line)
    close_activation()
    if table is not None:
        round_block("final")
    s = header.get("Summary") or {}
    if as_json:
        print(json.dumps({"kind": "game", "seed": header.get("Seed"), "outcome": s.get("Outcome"),
                          "winner": s.get("Winner"), "rounds": s.get("Rounds")}))
        for rec in records:
            print(json.dumps(rec))
        return 0
    print("# seed %s | %s | rounds %s | winner %s" % (header.get("Seed"), s.get("Outcome"), s.get("Rounds"),
                                                      s.get("Winner")))
    print("\n".join(out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
