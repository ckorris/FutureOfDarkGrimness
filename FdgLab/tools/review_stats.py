#!/usr/bin/env python3
"""Behaviour counts across digested review games (#474): how two bots handle the same army.

    python3 FdgLab/tools/review_stats.py FdgLab/reports/474-review [--prefix tac] [--by-army]
    python3 FdgLab/tools/review_stats.py FdgLab/reports/474-review --prefix tac --games    one line per game
    python3 FdgLab/tools/review_stats.py FdgLab/reports/474-review --prefix tac --bands [KEY ...]

Reads <dir>/<prefix>-<a>-<b>/digest/*.jsonl (replay_digest.py --json). In a cell the marked side is profile A
piloting army <a>; the other side is profile B piloting <b>. With both directions of a pairing present, each army
is seen under both bots against the same opponent army, so a difference in a row is the bot, not the army.

--games lists each game from the marked side: result, then per round "markers ours-theirs, points alive
ours/theirs" - the quick way to pick the games worth reading (a lead lost in round 4, an early collapse).
--bands counts attacks by distance band (shots at <=9", 9-12", >12" at the moment of the shot; charges from <=6" or
>6" at the start of the activation) with wounds per attack - the bands OPR 3.6's range-conditional rules use
(Sturdy, Ferocious). KEY filters rows, e.g. "vs dg" (attacks on Dwarf Guilds) or "as ork" (attacks by Orks).

Every figure is a count of plain events (what the unit did, where it ended, what happened to it by the end of
the round); nothing here judges a decision. Small numbers - read as patterns, not rates to three digits.
"""
import glob
import json
import os
import sys
from collections import defaultdict

SEIZE = 3.0


def load(root, prefix):
    games = []
    for cell in sorted(glob.glob(os.path.join(root, prefix + "-*-*"))):
        if not os.path.isdir(cell):
            continue
        _, a, b = os.path.basename(cell).split("-")
        for f in sorted(glob.glob(os.path.join(cell, "digest", "*.jsonl"))):
            recs = [json.loads(l) for l in open(f)]
            games.append({"cell": os.path.basename(cell), "a": a, "b": b, "file": f, "recs": recs})
    return games


def list_games(games):
    for g in games:
        recs = g["recs"]
        ms = next((r["slot"] for r in recs if r["kind"] == "round" and r["marked"]), None)
        if ms is None:
            print("%-12s %s  no marked side" % (g["cell"], os.path.basename(g["file"])))
            continue
        game = recs[0]
        res = "T" if game.get("outcome") == "Tie" else ("W" if "(slot %d)" % ms in (game.get("winner") or "") else "L")
        tr = {}
        for r in recs:
            if r["kind"] == "round" and r["title"] != "after deployment":
                tr.setdefault(r["round"], {})[r["marked"]] = (r["held"], r["pts_alive"])
        line = " ".join("R%d %d-%d %4d/%4d" % (k, v[True][0], v[False][0], v[True][1], v[False][1])
                        for k, v in sorted(tr.items()) if True in v and False in v)
        print("%-12s %-10s %s  %s" % (g["cell"], os.path.basename(g["file"])[:-6], res, line))


def bands(games, names, want):
    C = defaultdict(lambda: [0, 0.0, 0])  # (bot, army key, band) -> [attacks, wounds, targets wiped]
    for g in games:
        for r in g["recs"]:
            if r["kind"] != "act":
                continue
            bot = names[0] if r["marked"] else names[1]
            own, tgt = (g["a"], g["b"]) if r["marked"] else (g["b"], g["a"])
            for t in r["targets"]:
                if t["how"] == "shot":
                    d = t.get("dist")
                    if d is None:
                        continue
                    band = "shot <=9" if d <= 9.0 else ("shot 9-12" if d <= 12.0 else "shot >12")
                elif "Charge" in (r["actions"] or []):
                    d = t.get("origin_dist")
                    if d is None:
                        continue
                    band = "charge <=6" if d <= 6.0 else "charge >6"
                else:
                    continue
                for key in ((bot, "vs " + tgt, band), (bot, "as " + own, band)):
                    c = C[key]
                    c[0] += 1
                    c[1] += t["wounds"]
                    c[2] += 1 if t["models_after"] == 0 else 0
    for key in sorted(C):
        if want and key[1] not in want:
            continue
        n, w, k = C[key]
        print("%-11s %-8s %-11s n=%4d  wounds/attack %.2f  wiped %2d%%" % (key[0], key[1], key[2], n, w / n,
                                                                          100 * k / n))


def main():
    args = sys.argv[1:]
    root = args[0]
    prefix = args[args.index("--prefix") + 1] if "--prefix" in args else "tac"
    by_army = "--by-army" in args
    names = ("Strategist", "Tactician") if prefix == "tac" else ("new", "frozen")
    games = load(root, prefix)
    if "--games" in args:
        list_games(games)
        return 0
    if "--bands" in args:
        bands(games, names, [a for a in args[args.index("--bands") + 1:] if not a.startswith("--")])
        return 0
    S = defaultdict(lambda: defaultdict(float))  # key -> counter

    for g in games:
        recs = g["recs"]
        game = recs[0]
        rounds = defaultdict(dict)  # round -> slot -> round record (state at END of that round)
        marked_slot = None
        for r in recs:
            if r["kind"] == "round":
                # a block titled "end of round N" / "final" describes the end of round r["round"]
                if r["title"] != "after deployment":
                    rounds[r["round"]][r["slot"]] = r
                if r["marked"]:
                    marked_slot = r["slot"]
        win = game.get("winner") or ""
        for r in recs:
            if r["kind"] == "round" and r["title"] == "final":
                bot = names[0] if r["marked"] else names[1]
                army = g["a"] if r["marked"] else g["b"]
                for key in ([bot] + ([bot + "/" + army] if by_army else [])):
                    c = S[key]
                    c["games"] += 1
                    c["final_held"] += r["held"]
                    c["final_pts_alive"] += r["pts_alive"]
                    c["wins"] += 1 if ("(slot %d)" % r["slot"]) in win else 0
                    c["ties"] += 1 if game.get("outcome") == "Tie" else 0
            if r["kind"] == "round" and r["title"].startswith("end of round"):
                bot = names[0] if r["marked"] else names[1]
                army = g["a"] if r["marked"] else g["b"]
                for key in ([bot] + ([bot + "/" + army] if by_army else [])):
                    S[key]["held_r%d" % r["round"]] += r["held"]
            if r["kind"] != "act":
                continue
            bot = names[0] if r["marked"] else names[1]
            army = g["a"] if r["marked"] else g["b"]
            acts = r["actions"] or []
            shot = any(t["how"] == "shot" for t in r["targets"])
            fought = any(t["how"] == "fought" for t in r["targets"]) and "Charge" in acts
            idle_shaken = any("Shaken - stays idle" in n for n in r["notes"])
            end = rounds.get(r["round"], {}).get(r["slot"])
            end_models = (end or {}).get("models", {}).get(r["unit"])
            for key in ([bot] + ([bot + "/" + army] if by_army else [])):
                c = S[key]
                c["acts"] += 1
                rd = "r%d" % r["round"]
                c["acts_" + rd] += 1
                if idle_shaken:
                    c["shaken_idle"] += 1
                    continue
                c["free_acts"] += 1
                if shot:
                    c["shot"] += 1
                    c["shot_" + rd] += 1
                if fought:
                    c["charged"] += 1
                    c["charged_" + rd] += 1
                    dealt = sum(t["wounds"] for t in r["targets"] if t["how"] == "fought")
                    taken = r["wounds_taken"]
                    c["charge_dealt"] += dealt
                    c["charge_taken"] += taken
                    if taken > dealt:
                        c["charge_lost"] += 1
                    if any(t["models_after"] == 0 for t in r["targets"] if t["how"] == "fought"):
                        c["charge_wiped_target"] += 1
                if not shot and not fought:
                    c["no_attack"] += 1
                    c["no_attack_" + rd] += 1
                    if r["round"] >= 2 and r["offered"] and ("Shoot" in r["offered"] or "Charge" in r["offered"]):
                        c["no_attack_though_offered"] += 1
                if r["moved"] > 0.3:
                    c["moved"] += 1
                    c["move_inches"] += r["moved"]
                    c["move_inches_" + rd] += r["moved"]
                    c["moved_" + rd] += 1
                else:
                    c["stood"] += 1
                    c["stood_" + rd] += 1
                # marker discipline
                ob, oa = r["obj_before"], r["obj_after"]
                if ob and oa:
                    if ob[0] <= SEIZE:
                        c["started_on_marker"] += 1
                        still = oa[0] <= SEIZE
                        if not still:
                            c["stepped_off_marker"] += 1
                    if oa[0] <= SEIZE:
                        c["ended_on_marker"] += 1
                        c["ended_on_marker_" + rd] += 1
                    elif oa[0] <= 6.0 and r["models_after"] > 0:
                        c["ended_3_to_6_from_marker"] += 1
                        c["ended_3_to_6_from_marker_" + rd] += 1
                # exposure: ended its own activation inside 6in of an enemy without having charged,
                # then lost half or more of what it had left by the end of the round
                ea = r["enemy_after"]
                if r["models_after"] > 0 and end_models is not None:
                    lost_half = end_models <= r["models_after"] / 2.0 if r["models_after"] > 1 else end_models == 0
                    if ea is not None and ea <= 6.0 and not fought:
                        c["ended_within_6_of_enemy"] += 1
                        if lost_half:
                            c["...then_lost_half_by_round_end"] += 1
                            c["...pts_of_those"] += r["pts"] if end_models == 0 else 0
                    if lost_half:
                        c["lost_half_after_acting"] += 1
                    if end_models == 0:
                        c["destroyed_after_acting"] += 1
                        c["destroyed_pts"] += r["pts"]

    keys = sorted(S)
    rows = [
        ("games", None), ("wins", None), ("ties", None),
        ("final_held", "games"), ("held_r1", "games"), ("held_r2", "games"), ("held_r3", "games"),
        ("final_pts_alive", "games"),
        ("acts", None), ("shaken_idle", "acts"),
        ("shot", "free_acts"), ("charged", "free_acts"), ("no_attack", "free_acts"),
        ("no_attack_r1", "acts_r1"), ("no_attack_r2", "acts_r2"), ("no_attack_r3", "acts_r3"),
        ("no_attack_r4", "acts_r4"),
        ("no_attack_though_offered", "free_acts"),
        ("stood", "free_acts"), ("move_inches", "moved"), ("move_inches_r1", "moved_r1"),
        ("move_inches_r2", "moved_r2"), ("move_inches_r3", "moved_r3"), ("move_inches_r4", "moved_r4"),
        ("charge_lost", "charged"), ("charge_wiped_target", "charged"), ("charge_dealt", "charged"),
        ("charge_taken", "charged"),
        ("ended_on_marker", "free_acts"), ("ended_on_marker_r4", "acts_r4"),
        ("ended_3_to_6_from_marker", "free_acts"), ("ended_3_to_6_from_marker_r4", "acts_r4"),
        ("started_on_marker", "free_acts"), ("stepped_off_marker", "started_on_marker"),
        ("ended_within_6_of_enemy", "free_acts"), ("...then_lost_half_by_round_end", "ended_within_6_of_enemy"),
        ("lost_half_after_acting", "free_acts"), ("destroyed_after_acting", "free_acts"),
        ("destroyed_pts", "games"),
    ]
    print("%-34s" % ("prefix=%s, %d games" % (prefix, len(games))) + "".join("%22s" % k for k in keys))
    for name, denom in rows:
        line = "%-34s" % (name + (" / " + denom if denom else ""))
        for k in keys:
            v = S[k][name]
            if denom is None:
                line += "%22s" % ("%d" % v)
            else:
                d = S[k][denom]
                ratio = v / d if d else 0.0
                if name.startswith("move_inches") or name in ("final_held", "final_pts_alive", "destroyed_pts",
                                                               "charge_dealt", "charge_taken") or name.startswith("held_"):
                    line += "%22s" % ("%.2f (%d/%d)" % (ratio, v, d))
                else:
                    line += "%22s" % ("%.0f%% (%d/%d)" % (100 * ratio, v, d))
        print(line)
    return 0


if __name__ == "__main__":
    sys.exit(main())
