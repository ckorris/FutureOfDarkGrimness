#!/bin/bash
# #474 bench arms on the 3.6 2k panel (pool.json points-2k, 4 cells), benchmark budget, paired seeds.
# `bench` binds profile A to ARMY A (the side swap only exchanges seats), so a single arm's "A score" is
# profile + army advantage together: identical bots score ~63% as A on this panel. Every comparison is
# therefore run in BOTH directions and read as (fwd + (100 - rev)) / 2 per cell.
#   net   / rnet    Strategist (shipped V1 net leaf) vs Tactician, and reversed - the 2k re-measure #442 D11 left open
#   hand  / rhand   Strategist (hand leaf) vs Tactician, and reversed            - its control
#   floor           Strategist vs StrategistV1 while identical (= fwd at the freeze point): the army bias itself
#   fwd   / rev     Strategist (live) vs StrategistV1 (frozen), and reversed     - the retune measurement
# Resumable: rerun with the same out dir (bench.progress.jsonl).
# floor / fwd / rev need the frozen bot, removed after the gate (engine 43a21d2c, 2026-11-15); to run them again
# regenerate it with freeze_strategist.py. Kept as the record of how the #474 arms were run.
# Usage: 474-bench.sh <out-dir> <games-per-cell> <arm>...
set -u
cd "$(dirname "$0")/../.." || exit 1
OUT=${1:?out dir}; GAMES=${2:?games per cell}; shift 2
[ $# -gt 0 ] || { echo "no arms named"; exit 2; }
DOP=${DOP:-6}; SEED_BASE=${SEED_BASE:-7000}
BIN=${FDGLAB_BIN:-FdgLab/bin/Release/net8.0/FdgLab}
# Workstation GC: .NET 8.0.26 Server GC segfaults on this workload (#191 ledger 2026-09-08/09; the older
# hard-limit + RetainVM + libclrgc recipe crashed both Strategist arms inside 70 s on 2026-11-12). Outcomes are
# GC-independent (#392). Each arm retries from its progress file if the process still dies.
export DOTNET_gcServer=0
mkdir -p "$OUT"
run() { # label, profile-a, profile-b, extra flags...
  local label=$1 a=$2 b=$3 code=1 attempt; shift 3
  echo "=== ARM $label ($a vs $b) bin=$BIN start $(date)"
  for attempt in 1 2 3 4 5 6 7 8; do
    "$BIN" bench --panel points-2k --profile-a "$a" --profile-b "$b" --dop "$DOP" --search-budget benchmark \
      --games "$GAMES" --seed-base "$SEED_BASE" --timeout 1800 "$@" --out "$OUT/$label" >> "$OUT/$label.log" 2>&1
    code=$?
    [ $code -eq 0 ] && break
    echo "=== ARM $label attempt $attempt exit=$code, resuming $(date)"
  done
  echo "=== ARM $label exit=$code $(date)"
  grep "^|" "$OUT/$label/bench.md" | sed 's/  */ /g'
}
for arm in "$@"; do
  case "$arm" in
    net)   run net   strategist tactician ;;
    rnet)  run rnet  tactician strategist ;;
    hand)  run hand  strategist tactician --evaluator hand ;;
    rhand) run rhand tactician strategist --evaluator hand ;;
    floor) run floor strategist strategistv1 ;;
    fwd)   run fwd   strategist strategistv1 ;;
    rev)   run rev   strategistv1 strategist ;;
    *) echo "unknown arm $arm"; exit 2 ;;
  esac
done
echo "=== 474 BENCH DONE $(date)"
