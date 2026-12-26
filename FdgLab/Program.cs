using FDG;
using FdgLab;

// FdgLab (#194): self-play harness for the Tactician AI effort (#191). Engine-only dependency; see
// docs/ai-agent-plan.md sections 6-7 for what each command is for.

return args.FirstOrDefault() switch
{
    "bench" => await RunBench(args.Skip(1).ToArray()),
    "smoke" => await RunSmoke(args.Skip(1).ToArray()),
    "probes" => await RunProbes(args.Skip(1).ToArray()),
    "ask" => await FdgLab.Ask.RunAsync(args.Skip(1).ToArray()), // #474 decision review
    "analyze" => TryApplyWeights(args) ? FdgLab.Analyze.Run(args.Skip(1).ToArray()) : 2, // #474: --weights here too
    "b0" => await FdgLab.B0Spike.RunAsync(args.Skip(1).ToArray()),
    "selfplay" => await RunSelfPlay(args.Skip(1).ToArray()),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("""
        FdgLab - self-play harness (#194)

        Commands:
          bench   --a <army> --b <army> | --pool <dir|name> | --panel <name>   seeded, side-swapped
                                     benchmark matrix. --pool takes a directory of .fdgarmy
                                     files or a named list from pool.json ("main-2k" = the
                                     eight shipped 2k lists in armies/GDF). --panel reads FdgLab/armies/pool.json's
                                     named generalization panel (B+C campaign, docs/tactician-bc-
                                     campaign.md sec 5): points-1k | points-3k | points-4k |
                                     shape-2v2
                                     #191: every completed game is appended to --out's
                                     bench.progress.jsonl immediately, and a rerun with the SAME
                                     --out (and the same matchup-producing args) resumes from it
                                     instead of replaying already-recorded games - a process-level
                                     crash mid-cell loses only its in-flight games, not the whole
                                     cell. See --fresh below to force a real full rerun instead.
                  [--profile-a P] [--profile-b P]  AI per army side: solorules | tactician (#191 A4)
                  [--pause-file PATH]  before each game, wait while PATH exists (cooperative pause
                                     so a soak/self-play driver can share the box, B+C campaign)
                  [--weights "Name=V;Name=V"]  override TacticianWeights fields for this process
                                     (#191 automated tuning; recorded in the report header)
                  [--games N]        total games per matchup (default 200; played as N/2 seeds x 2 sides)
                  [--seed-base S]    first seed (default 1000)
                  [--dop D]          concurrent games (default: min(16, cores))
                  [--timeout T]      per-game watchdog seconds (default 120; 900 when either
                                     profile is 'strategist' - a search spends 1-2s per activation)
                  [--dice realistic|probabilistic]   (default realistic)
                  [--out DIR]        report directory (default FdgLab/reports)
                  [--dump-logs DIR]  write each game's full log (stable filenames - diff two runs
                                     file by file to hunt divergence, #210); [--trace] adds the
                                     #198 position-write trace next to each log; [--replays] adds
                                     each game's .fdgreplay (#474; opens in the app's replay viewer)
                                     [--log-decisions] adds each planning AI's narration, incl. the
                                     Strategist's "search ..." line per activation (iterations bought)
                  [--shard I/N]      play every Nth game of the list, offset I (0-based), into this
                                     --out; run N processes (--dop 1 each) and concatenate their
                                     bench.progress.jsonl. One process does not scale searches across
                                     concurrent games: at --dop 6 a clock budget buys about a tenth of
                                     its iterations (#474, 2026-11-14)
                  [--triangle]       pool: unordered pairs only (pre-2026-07-10 shape; skews the
                                     aggregate toward profile A's alphabetically-early armies)
                  [--evaluator PATH|hand]   #191 step 14/15b: the Strategist's leaf. A weights JSON
                                       (from FdgLab/python/train.py --export) plays that net;
                                       'hand' plays the hand-weighted evaluator, the control arm.
                                       DEFAULT since 2026-09-07 is the SHIPPED net, not hand - every
                                       bench before that date measured the hand leaf, so pass
                                       '--evaluator hand' to reproduce one. Stamped in every report.
                  [--blend W]          #191 C4: with --evaluator PATH, play W net + (1-W) hand (the
                                       slice's middle arm; W in (0,1)). Also honoured by selfplay.
                  [--round-end W]   #191: side A's Strategist adds W x the round-end projection's change in
                                       objective margin to every leaf value (W in [0, 2]); side B does not.
                  [--plan P[,F[,L]]]  #191 plan layer: side A's Strategist gives every unit a marker job -
                                       P x job progress in the move priors, F x the replies beyond the worst
                                       one, L x job closeness on the leaf (defaults 1,1,0); side B does not.
                  [--refine-ladder]  #191: side A's halved moves search back up toward what blocked them
                  [--old-bot]        #191: side A plays as the shipped Strategist (no routing, formation or assist fixes)
                  [--setup-off LIST] #501: side A plays without these game-setup facets (side, cover, hide, objective,
                                       or all); side B keeps them. Read inverted.
                  [--setup-off-b LIST] #501: the same switch for side B (leave one facet out of the new setup).
                  [--only-games FILE] #501: play only the games listed ("matchupIndex seed fwd|swp" per line);
                                       shards split the listed games.
                  [--scan-side-choice FILE] #501: play nothing; record per game whether the Tactician's side
                                       choice would leave the first zone offered, and which side chose.
                  [--no-route-units] #191: side A's Strategist stops re-routing move candidates around enemy units
                                       standing in the lane; side B keeps terrain-only routes.
                  [--candidate-budget N]   #191 search perf pass: macro-actions planned+scored per
                                     unit per opened node (default 16). Breadth vs depth; stamped
                                     in the report header beside the search budget.
                  [--search-budget benchmark|interactive|iters:N]   #191 step 10: what a Strategist
                                     thinks under. Default benchmark (1-2s/activation, what every
                                     bench before 2026-09-05 measured); interactive is the 5-10s
                                     budget that actually ships to players (~4.3x the time at 2k).
                                     Recorded in the report header either way.
                  [--search-shape "c=F;alpha=F;exploration=F;continuation=N"]   #191 2026-09-09:
                                     the breadth/depth knobs, as opposed to the budget. Widening is
                                     k(N)=ceil(C*N^alpha) per unit branch; exploration is the PUCT
                                     weight; continuation is how many natural activations an edge
                                     plays before the child boundary. An iteration sweep on 2026-09-09
                                     found max depth PINNED at 6 from 64 to 512 iterations on both a
                                     3-unit and a 7-unit root, so these - not the budget - are what
                                     decides how deep the bot looks. All four were tuned at B4 on a
                                     20-iteration measurement. Stamped in the report header.
                  [--search-shape-b SPEC]   #191 2026-09-09: side B's shape, companion to
                                     --search-budget-b. Two shapes head to head is far better powered
                                     than comparing each against a common opponent (the Strategist is
                                     at ~78% vs the Tactician, so a 3-point shape difference needs
                                     ~1500 games/arm there against ~400 for a direct match). Side B
                                     inherits side A's budget unless --search-budget-b says otherwise.
                  [--search-budget-b BUDGET]   #191 2026-09-09: side B's budget when it must differ
                                     from side A's - the Strategist/Mastermind iteration ladder
                                     plays e.g. --search-budget iters:512 --search-budget-b
                                     iters:256. Omitted = both sides think under the same budget.
                  [--fresh]          #191: ignore/delete any bench.progress.jsonl already in --out
                                     instead of resuming from it (a deliberate full rerun reusing an
                                     old --out dir - changed weights, changed engine, etc.)
          smoke   [--seed S] [--a <army>] [--b <army>]   one game, prints the record
                  [--profile-a P] [--profile-b P]        AI per slot: solorules | tactician |
                                                         gunline (scripted human stand-in: holds
                                                         its line, shoots, claims safe objectives)
                  [--timing-breakdown]  per-request-type decision cost for the game (#191 step 3/5)
                  [--log-decisions]  with --dump-logs: interleave each planning AI's Choose Action
                                     narration ("[ai N] plan ..." + full scored candidate table)
                                     into the game log - a decision replay (#191 tooling)
                  --ffa [--a/-b/-c/-d <army>] [--profile P] [--seed S] [--timeout T]   #191 campaign
                                     step 10 "ffa-smoke" gate cell: one 4-slot free-for-all game
                                     (own-team-each), default 4 distinct 2k armies, must produce a
                                     GameResult with no fault
          analyze <save.fdgsave> [--unit substr] [--no-board] [--scene] [--terms] [--candidates N]   per-unit Tactician candidate-score
                  dump + the action it would take from that exact state - point it at a parked
                  save from a hand-played game (#191 tooling); [--urgency] prepends each army's
                  activation-urgency table + the unit the resolver would pick next (#389)
          ask <save.fdgsave> [--iters 48,192] [--seeds N] [--evaluator hand] [--top 6] [--brief] [--branches] [--board] [--plan P[,F[,L]]] [--no-route-units] [--budget interactive]
                  #474: what the
                  Strategist's search plays from that position at each search effort (iterations per worker, no
                  clock), with the root table (visits, value, scorer prior). The save is a replay cut at a
                  ChooseUnitToActivateRequest step (FdgRaylib --replay F --at N --make-save S).
          b0      [--a <army>] [--b <army>] [--label L] [--profile P] [--boundary N | --round R]
                  [--round-trips N] [--advances N] [--soak N] [--timeout S]
                  [--search-iterations N [--search-budget benchmark|interactive] [--search-workers W]]
                  [--search-shape SPEC]  reshape every search this run does (see bench above)
                  [--shape-sweep "SPEC|SPEC|..."]  #191 2026-09-09: replaces phase (d)'s widening
                  ladder, which only ever walked C down to 0.5 - the SHIPPED value - and so could
                  never say whether narrower buys depth. Each SPEC prints nodes/depth/closed
                  edges/root edges opened at the same iteration budget.
                  (--round R captures the first boundary of round R; --search-budget adds a
                  time-budgeted search from that boundary and prints its max depth - #191 step 10)
                  #191 Phase B spike (campaign step 3): measures GameSaveSerializer round-trip cost
                  on a real mid-game boundary snapshot, the cost of resuming it and advancing
                  EXACTLY one activation, and whether simulated games stop/abandon without leaks.
                  Pure measurement - no Tactician behavior changes.
          probes  [--dir DIR]   #191 campaign step 10 (plan sec 6.2): runs every ScenarioCompiler
                  JSON in DIR (default FdgLab/probes/) with a "<name>.expect.json" sidecar through
                  UctSearch, checks the prescribed unit/action, prints PASS/FAIL - exit 1 if any
                  fail (last-round-steal, charge-vs-shoot gate the B-merge).
                  --feasibility [--games N] [--seed-base S] [--a/--b <army>]   #191 A3 gate metric:
                  shadow-runs the MacroActionGenerator at every movement decision of real games and
                  reports the fraction of activations with a valid non-Hold candidate (target >= 95%)
          selfplay [--mix FdgLab/armies/mix.json] (armies drawn from FdgLab/armies/pool.json,
                  same manifest as bench --panel; held-out pairings are always excluded)
                  [--out DIR] [--dop 12] [--seed-base 1000] [--games-per-file 200]
                  [--entity-sample-rate 0.05] [--boundary-sample-every 4] [--timeout S]
                  [--pause-file PATH] [--max-batches N] [--evaluator PATH]   #191 campaign step 4: C1 self-play data
                  generation. Samples (points level, shape, armies, profiles) from --mix, plays
                  games, writes gzipped JSONL batches under --out (schema docs/tactician-c1-
                  schema.md); restartable - resumes after the last complete batch found in --out.
                  --max-batches bounds the run (omit for the real unattended launch).
                  --sample-only N prints what seeds seed-base..+N-1 would play and plays nothing.
                  A mix level may be {"draw":"random","system":"AoF","points":"2k","shape":"1v1|2v2"}
                  (#191 D8): lists drawn from armies/<system>, minus pool.json heldOutLists.
                  #191 step 12b (B-play channel): a mix entry may name "searchBudget":
                  benchmark|interactive and "searchWorkers" (default 4) - a Strategist in that
                  entry thinks under it (unnamed = the bench's benchmark/4). Each game line in
                  the output records search_budget + evaluator. See armies/mix-strategist.json.

        An <army> is a .fdgarmy path, 'builtin' (the CLI's EOF-fallback test army), or
        'builtin-basic' (builtin minus its Ambush unit - the harness-determinism gate army, see #198).
        """);
    return 2;
}

static async Task<int> RunBench(string[] args)
{
    string? a = Arg(args, "--a");
    string? b = Arg(args, "--b");
    string? pool = Arg(args, "--pool");
    string? panel = Arg(args, "--panel");

    var matchups = new List<Matchup>();
    if (panel != null)
    {
        var loaded = Pool.LoadPanel(panel);
        if (loaded == null) return 2;
        matchups.AddRange(loaded);
    }
    else if (pool != null)
    {
        // Every ORDERED pair plus each self-mirror once (Chris, 2026-07-10): profile A binds to
        // army A, so an unordered triangle made profile A play alphabetically-early armies far
        // more often (Hives in 8 matchups, Robot Legions in 1) and skewed the aggregate toward
        // its best armies. Ordered pairs give every army equal coverage on both sides of the
        // profile split. --triangle restores the old (cheaper, skewed) shape for comparisons.
        // #462: a directory, or a named list from pool.json ("main-2k" = the eight shipped 2k lists).
        string[] armies;
        if (Directory.Exists(pool))
        {
            armies = Directory.GetFiles(pool, "*.fdgarmy").OrderBy(p => p).ToArray();
        }
        else
        {
            IReadOnlyList<string>? named = Pool.LoadArmyPool(pool);
            if (named == null) return 2;
            armies = named.ToArray();
        }
        if (armies.Length == 0) { Console.Error.WriteLine($"No .fdgarmy files in {pool}"); return 2; }
        string? missing = armies.FirstOrDefault(p => !File.Exists(p));
        if (missing != null) { Console.Error.WriteLine($"--pool {pool}: army not found: {missing}"); return 2; }
        bool triangle = args.Contains("--triangle");
        for (int i = 0; i < armies.Length; i++)
            for (int j = triangle ? i : 0; j < armies.Length; j++)
                matchups.Add(Matchup.OneVsOne(armies[i], armies[j]));
    }
    else if (a != null && b != null)
    {
        matchups.Add(Matchup.OneVsOne(a, b));
    }
    else
    {
        Console.Error.WriteLine("bench needs --a and --b, or --pool, or --panel. See 'fdglab' for usage.");
        return 2;
    }

    if (!TryProfileArg(args, "--profile-a", out FDG.Ai.EAiProfile benchProfileA) ||
        !TryProfileArg(args, "--profile-b", out FDG.Ai.EAiProfile benchProfileB))
        return 2;

    if (!TryApplyWeights(args)) return 2;
    if (!TrySearchBudgetArg(args, out FDG.Ai.Tactician.Search.UctOptions? searchBudgetB,
            out string? searchBudgetLabelB, "--search-budget-b"))
        return 2;
    if (!TrySearchBudgetArg(args, out FDG.Ai.Tactician.Search.UctOptions? searchBudget,
            out string? searchBudgetLabel))
        return 2;
    // #191 search perf pass: --candidate-budget N caps the macro-actions the search plans and scores
    // per unit at every opened node (SearchOptions.CandidateBudget, default 16). The stopwatch split
    // measured ~56% of an iteration in that enumeration while the search expands ~2 of the 16, so this
    // is the breadth-vs-depth knob: fewer candidates, more iterations per second. A different bot, so
    // it is stamped beside the budget in the report header.
    if (Arg(args, "--candidate-budget") is string candidateRaw)
    {
        if (!int.TryParse(candidateRaw, out int candidateBudget) || candidateBudget < 1)
        {
            Console.Error.WriteLine($"--candidate-budget: '{candidateRaw}' is not a positive integer.");
            return 2;
        }
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudget = baseBudget with { Tree = baseBudget.Tree with { CandidateBudget = candidateBudget } };
        searchBudgetLabel = $"{searchBudgetLabel ?? "benchmark (1-2s/activation)"}, candidate budget {candidateBudget}";
    }
    // #191 2026-09-09: --search-shape reshapes the search's breadth/depth (widening C/alpha, PUCT
    // exploration, continuation) without touching the budget. The 2026-09-09 iteration sweep found
    // max depth pinned at 6 from 64 to 512 iterations, so these - not the budget - are what decides
    // how deep the bot looks. All four were tuned at B4 on a 20-iteration measurement.
    if (Arg(args, "--search-shape") is string shapeSpec)
    {
        if (!SearchShape.TryParse(shapeSpec, out SearchShape? benchShape, out string? shapeError))
        {
            Console.Error.WriteLine($"--search-shape: {shapeError}. Syntax: {SearchShape.Syntax}");
            return 2;
        }
        searchBudget = benchShape!.ApplyTo(searchBudget ?? GameRunner.LabSearchBudget);
        if (searchBudgetB != null) searchBudgetB = benchShape.ApplyTo(searchBudgetB);
        searchBudgetLabel = $"{searchBudgetLabel ?? "benchmark (1-2s/activation)"}, shape {benchShape.Label}";
    }
    // #191 2026-09-09: side B's SHAPE, the companion to --search-budget-b. Two shapes played head to
    // head is far better powered than comparing each one's win rate against a common opponent: the
    // Strategist sits at ~78% vs the Tactician, so a 3-point shape difference needs ~1500 games per
    // arm there, against ~400 for a direct match. Side B inherits side A's budget unless
    // --search-budget-b says otherwise, so "same budget, different shape" is the default comparison.
    if (Arg(args, "--search-shape-b") is string shapeSpecB)
    {
        if (!SearchShape.TryParse(shapeSpecB, out SearchShape? benchShapeB, out string? shapeErrorB))
        {
            Console.Error.WriteLine($"--search-shape-b: {shapeErrorB}. Syntax: {SearchShape.Syntax}");
            return 2;
        }
        searchBudgetB = benchShapeB!.ApplyTo(searchBudgetB ?? searchBudget ?? GameRunner.LabSearchBudget);
        searchBudgetLabelB = $"{searchBudgetLabelB ?? searchBudgetLabel ?? "benchmark (1-2s/activation)"}"
                           + $", shape {benchShapeB.Label}";
    }
    // #191 Phase D step D6: --net PATH puts a token net (d_export.py weights) into SIDE A's search:
    // --net-policy W blends it into both prior levels, --net-value W into the leaf value (each in
    // [0, 1], default 0 = that half is today's Strategist). Side B keeps the budget it would have had
    // without the flag, so the run is candidate (A) against incumbent (B), seats swapped every other game.
    if (Arg(args, "--net") is string netPath)
    {
        if (!File.Exists(netPath)) { Console.Error.WriteLine($"--net: no such file '{netPath}'."); return 2; }
        if (!TryBlendArg(args, "--net-policy", out float netPolicy) || !TryBlendArg(args, "--net-value", out float netValue))
            return 2;
        FDG.Ai.Tactician.Learning.TokenNet tokenNet;
        try { tokenNet = FDG.Ai.Tactician.Learning.TokenNet.FromFile(netPath); }
        catch (Exception error) { Console.Error.WriteLine($"--net: {error.Message}"); return 2; }
        if (!tokenNet.TrainedWithoutBoundary)
        {
            Console.Error.WriteLine("--net: these weights were trained WITH the activation-boundary globals; a search "
                + "serves them as zero. Retrain with d_train.py's default (no --keep-boundary) and export again.");
            return 2;
        }
        FDG.Ai.Tactician.Search.UctOptions incumbent = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= incumbent;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = incumbent with
        {
            Net = FDG.Ai.Tactician.Search.NetGuidance.Create(tokenNet, netPolicy, netValue),
        };
        searchBudgetLabel = $"{searchBudgetLabel ?? "benchmark (1-2s/activation)"}, token net {Path.GetFileName(netPath)} "
            + string.Create(System.Globalization.CultureInfo.InvariantCulture, $"(policy {netPolicy:0.##}, value {netValue:0.##})");
    }
    // #191 (2026-12-17): --round-end W gives side A's Strategist the round-end correction on its leaf
    // (RoundEndCorrectedEvaluator, W in [0, 2]); side B keeps the budget it would have had. Composes
    // with --net (A gets both).
    if (Arg(args, "--round-end") is string roundEndRaw)
    {
        if (!float.TryParse(roundEndRaw, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float roundEnd) || roundEnd < 0f || roundEnd > 2f)
        {
            Console.Error.WriteLine($"--round-end: '{roundEndRaw}' is not a weight in [0, 2].");
            return 2;
        }
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= baseBudget;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = baseBudget with { RoundEndWeight = roundEnd };
        searchBudgetLabel = (searchBudgetLabel ?? "benchmark (1-2s/activation)")
            + string.Create(System.Globalization.CultureInfo.InvariantCulture, $", round-end {roundEnd:0.##}");
    }
    // #191 plan layer (2026-12-24): --plan PRIOR[,FOCUS[,LEAF]] gives side A's Strategist unit jobs
    // (PlanOptions); side B keeps the budget it would have had. Composes with --net and --round-end.
    if (Arg(args, "--plan") is string planRaw)
    {
        if (FDG.Ai.Tactician.PlanOptions.Parse(planRaw) is not { } plan)
        {
            Console.Error.WriteLine($"--plan: '{planRaw}' is not PRIOR[,FOCUS[,LEAF]] (0-4, 0-4, 0-2).");
            return 2;
        }
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= baseBudget;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = baseBudget with { Plan = plan };
        searchBudgetLabel = (searchBudgetLabel ?? "benchmark (1-2s/activation)") + ", " + plan;
    }
    // #191 Phase D (2026-12-24): re-routing move candidates around enemy units standing in
    // the lane is the default; --no-route-units turns it off for side A (a regression check, read inverted).
    // #191 Phase D (2026-12-25): --refine-ladder makes side A's halved moves search back up toward the obstacle.
    if (args.Contains("--refine-ladder"))
    {
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= baseBudget;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = baseBudget with { RefineLadder = true };
        searchBudgetLabel = (searchBudgetLabel ?? "benchmark (1-2s/activation)") + ", refined ladder";
    }
    // #191 (2026-12-25): --old-bot makes side A the shipped (pre-Phase-D) Strategist - terrain-only routes, no
    // #489 formation fixes, cast assists blind to earlier assists - so the whole set scores against it (read inverted).
    if (args.Contains("--old-bot"))
    {
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= baseBudget;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = baseBudget with { Legacy = true };
        searchBudgetLabel = (searchBudgetLabel ?? "benchmark (1-2s/activation)") + ", old bot";
    }
    // #501: --setup-off side,cover,hide,objective,lane (or all) switches those game-setup facets off for side A, so
    // side B's setup plays against the bot without them on the same seeds (read inverted).
    FDG.Ai.Tactician.ESetupFacet ParseSetupFacets(string flag, string text)
    {
        var facets = FDG.Ai.Tactician.ESetupFacet.None;
        foreach (string name in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            facets |= name.ToLowerInvariant() switch
            {
                "side" => FDG.Ai.Tactician.ESetupFacet.SideChoice,
                "cover" => FDG.Ai.Tactician.ESetupFacet.Cover,
                "hide" => FDG.Ai.Tactician.ESetupFacet.Hide,
                "objective" => FDG.Ai.Tactician.ESetupFacet.ObjectiveTerrain,
                "lane" => FDG.Ai.Tactician.ESetupFacet.LaneSpeed,
                "matchup" => FDG.Ai.Tactician.ESetupFacet.MatchupLane, // #191 A5-9, not part of "all"
                "all" => FDG.Ai.Tactician.ESetupFacet.SideChoice | FDG.Ai.Tactician.ESetupFacet.Cover
                    | FDG.Ai.Tactician.ESetupFacet.Hide | FDG.Ai.Tactician.ESetupFacet.ObjectiveTerrain
                    | FDG.Ai.Tactician.ESetupFacet.LaneSpeed,
                _ => throw new ArgumentException($"{flag}: unknown facet '{name}' (side, cover, hide, objective, lane, matchup, all)."),
            };
        return facets;
    }
    if (Arg(args, "--setup-off") is string setupOffText)
    {
        FDG.Ai.Tactician.ESetupFacet setupOff = ParseSetupFacets("--setup-off", setupOffText);
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= baseBudget;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = baseBudget with { SetupOff = setupOff };
        searchBudgetLabel = (searchBudgetLabel ?? "benchmark (1-2s/activation)") + ", setup off: " + setupOff;
    }
    // --setup-off-b does the same for side B, so one facet can be left out of the new setup while side A plays
    // with none of it (isolates which facet carries a result).
    if (Arg(args, "--setup-off-b") is string setupOffTextB)
    {
        FDG.Ai.Tactician.ESetupFacet setupOffB = ParseSetupFacets("--setup-off-b", setupOffTextB);
        searchBudgetB = (searchBudgetB ?? searchBudget ?? GameRunner.LabSearchBudget) with { SetupOff = setupOffB };
        searchBudgetLabelB = (searchBudgetLabelB ?? searchBudgetLabel ?? "benchmark (1-2s/activation)")
            + ", setup off: " + setupOffB;
    }
    if (args.Contains("--no-route-units"))
    {
        FDG.Ai.Tactician.Search.UctOptions baseBudget = searchBudget ?? GameRunner.LabSearchBudget;
        searchBudgetB ??= baseBudget;
        searchBudgetLabelB ??= searchBudgetLabel ?? "benchmark (1-2s/activation)";
        searchBudget = baseBudget with { RouteAroundUnits = false };
        searchBudgetLabel = (searchBudgetLabel ?? "benchmark (1-2s/activation)") + ", terrain-only routes";
    }
    if (Arg(args, "--net") == null && (Arg(args, "--net-policy") != null || Arg(args, "--net-value") != null))
    {
        Console.Error.WriteLine("--net-policy / --net-value need --net PATH.");
        return 2;
    }
    if (!TryEvaluatorArg(args, out FDG.Ai.Tactician.Search.IPositionEvaluator? benchEvaluator,
            out string? benchEvaluatorLabel))
        return 2;

    // #474: --shard I/N plays every Nth game of the list, offset I (0-based) - one process per shard.
    int shardIndex = 0, shardCount = 1;
    if (Arg(args, "--shard") is { } shardArg)
    {
        string[] parts = shardArg.Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[0], out shardIndex) || !int.TryParse(parts[1], out shardCount)
            || shardCount < 1 || shardIndex < 0 || shardIndex >= shardCount)
        {
            Console.Error.WriteLine("--shard takes I/N with 0 <= I < N (e.g. --shard 0/8).");
            return 2;
        }
    }
    var options = new BenchmarkOptions(
        Matchups: matchups,
        GamesPerMatchup: IntArg(args, "--games", 200),
        SeedBase: IntArg(args, "--seed-base", 1000),
        DegreeOfParallelism: IntArg(args, "--dop", Math.Min(16, Environment.ProcessorCount)),
        WatchdogSeconds: IntArg(args, "--timeout", DefaultWatchdogSeconds(benchProfileA, benchProfileB)),
        Randomness: Arg(args, "--dice") == "probabilistic" ? ERandomnessType.Probabilistic : ERandomnessType.Realistic,
        OutDir: Arg(args, "--out") ?? Path.Combine("FdgLab", "reports"),
        ProfileA: benchProfileA,
        ProfileB: benchProfileB,
        PauseFilePath: Arg(args, "--pause-file"),
        DumpLogsDir: Arg(args, "--dump-logs"),
        Trace: args.Contains("--trace"),
        Replays: args.Contains("--replays"),
        LogDecisions: args.Contains("--log-decisions"),
        ShardIndex: shardIndex,
        ShardCount: shardCount,
        WeightOverrides: Arg(args, "--weights"),
        Fresh: args.Contains("--fresh"),
        SearchBudget: searchBudget,
        SearchBudgetLabel: searchBudgetLabel,
        SearchBudgetB: searchBudgetB,
        SearchBudgetLabelB: searchBudgetLabelB,
        Evaluator: benchEvaluator,
        EvaluatorLabel: benchEvaluatorLabel,
        OnlyGamesFile: Arg(args, "--only-games"),
        ScanSideChoiceFile: Arg(args, "--scan-side-choice"));

    // #474 2026-11-14: one process does not scale searches across concurrent games. Under a CLOCK budget every
    // search still spends its wall time but buys a fraction of the iterations (median nodes per worker: 252 at
    // --dop 1, 63 at 3, 24 at 6), so the run silently measures a much weaker bot. iters:N is immune.
    bool searches = benchProfileA == FDG.Ai.EAiProfile.Strategist || benchProfileB == FDG.Ai.EAiProfile.Strategist;
    bool onTheClock = (searchBudget ?? GameRunner.LabSearchBudget).Iterations == null
                      || (searchBudgetB != null && searchBudgetB.Iterations == null);
    if (searches && onTheClock && options.DegreeOfParallelism > 1)
        Console.Error.WriteLine(
            $"WARNING: clock search budget at --dop {options.DegreeOfParallelism}: concurrent games in one process " +
            "starve each other's searches (about a tenth of the iterations at --dop 6). For a number that means " +
            "the stated budget use --search-budget iters:N, or --dop 1 with --shard I/N across processes (#474).");

    return await Benchmark.RunAsync(options);
}

static async Task<int> RunSmoke(string[] args)
{
    if (args.Contains("--ffa"))
        return await RunFfaSmoke(args);

    if (!TryProfileArg(args, "--profile-a", out FDG.Ai.EAiProfile profileA) ||
        !TryProfileArg(args, "--profile-b", out FDG.Ai.EAiProfile profileB))
        return 2;

    if (!TryApplyWeights(args)) return 2;

    var spec = GameSpec.TwoPlayer(
        Armies.LoadSlot(Arg(args, "--a") ?? Armies.BuiltinSpec) with { Profile = profileA },
        Armies.LoadSlot(Arg(args, "--b") ?? Armies.BuiltinSpec) with { Profile = profileB },
        seed: IntArg(args, "--seed", 42));

    // --repeat N: play the SAME spec N times in one process. Any variation between iterations is a
    // determinism bug — either leaked cross-game state or in-game nondeterminism (#193 contract).
    // --dump-logs DIR: write each iteration's full game log for transcript diffing.
    int repeat = IntArg(args, "--repeat", 1);
    string? dumpDir = Arg(args, "--dump-logs");
    bool trace = args.Contains("--trace"); // #198: dump the position-write trace alongside the log
    bool logDecisions = args.Contains("--log-decisions"); // #191 tooling: decision replay
    if (logDecisions && dumpDir == null)
    {
        Console.Error.WriteLine("--log-decisions needs --dump-logs DIR (the narration goes into the game log).");
        return 2;
    }
    if (dumpDir != null)
    {
        Directory.CreateDirectory(dumpDir);
        spec = spec with { CaptureLog = true, Trace = trace, LogDecisions = logDecisions };
    }

    bool anyFault = false;
    for (int i = 0; i < repeat; i++)
    {
        GameRecord record = await GameRunner.RunGameAsync(spec);
        if (dumpDir != null && record.Log != null)
            File.WriteAllLines(Path.Combine(dumpDir, $"game_{i:D2}_{record.Result.Outcome}.log"), record.Log);
        if (dumpDir != null && record.Trace != null)
            File.WriteAllLines(Path.Combine(dumpDir, $"game_{i:D2}_{record.Result.Outcome}.trace"), record.Trace);
        Console.WriteLine($"Game result: {record.Result.ToSummaryLine()}");
        if (args.Contains("--timing-breakdown") && record.DecisionsByType != null)
        {
            Console.WriteLine("Decision cost by request type (the Phase B question: what would a");
            Console.WriteLine("prescribed macro-action remove for free, vs what a cheap in-sim policy must own):");
            double grand = record.DecisionsByType.Values.Sum(v => v.TotalMs);
            foreach (var kv in record.DecisionsByType.OrderByDescending(kv => kv.Value.TotalMs))
                Console.WriteLine($"  {kv.Key,-34} {kv.Value.TotalMs,9:F0}ms {kv.Value.TotalMs / Math.Max(0.001, grand) * 100,5:F1}%  " +
                                  $"calls={kv.Value.Count,5} mean={kv.Value.TotalMs / Math.Max(1, kv.Value.Count),6:F2}ms");
            Console.WriteLine($"  {"TOTAL",-34} {grand,9:F0}ms");
        }
        if (repeat == 1)
            Console.WriteLine($"winner_army={record.WinnerArmy ?? "none"} wall={record.WallClock.TotalMilliseconds:F0}ms " +
                              $"decisions={record.Decisions.Count} (mean {record.Decisions.MeanMs:F2}ms, p95 {record.Decisions.P95Ms:F1}ms)");
        anyFault |= record.Result.Outcome == EGameOutcome.Fault;
    }
    return anyFault ? 1 : 0;
}

// #191 campaign step 10 (plan sec 5): "ffa-smoke" gate cell - one four-slot free-for-all game
// (every slot its own team, GameSpec's default) that must produce a GameResult with no fault.
// Four distinct armies, not a repeated one, so the FFA seating/turn-order path gets real variety.
static async Task<int> RunFfaSmoke(string[] args)
{
    if (!TryProfileArg(args, "--profile", out FDG.Ai.EAiProfile profile)) return 2;
    string[] defaultArmies =
    {
        "armies/GDF/2k - Alien Hives - Horde Melee.fdgarmy",
        "armies/GDF/2k - Battle Brothers - Elite Shooting.fdgarmy",
        "armies/GDF/2k - Orks - Horde Mixed.fdgarmy",
        "armies/GDF/2k - Robot Legions - Mixed.fdgarmy",
    };
    string[] armySpecs =
    {
        Arg(args, "--a") ?? defaultArmies[0], Arg(args, "--b") ?? defaultArmies[1],
        Arg(args, "--c") ?? defaultArmies[2], Arg(args, "--d") ?? defaultArmies[3],
    };
    var slots = armySpecs.Select(s => Armies.LoadSlot(s) with { Profile = profile }).ToList();
    var spec = new GameSpec(slots, IntArg(args, "--seed", 42), WatchdogSeconds: IntArg(args, "--timeout", 900));
    GameRecord record = await GameRunner.RunGameAsync(spec);
    Console.WriteLine($"Game result: {record.Result.ToSummaryLine()}");
    Console.WriteLine($"winner_army={record.WinnerArmy ?? "none"} wall={record.WallClock.TotalMilliseconds:F0}ms " +
                      $"decisions={record.Decisions.Count}");
    return record.Result.Outcome == EGameOutcome.Fault ? 1 : 0;
}

static async Task<int> RunProbes(string[] args)
{
    if (args.Contains("--feasibility"))
        return await RunFeasibilityProbe(args);

    // #191 campaign step 10 (plan sec 6.2; the 2026-07-11 handoff item 1 harness, built here): each
    // ScenarioCompiler JSON under --dir plus its "<name>.expect.json" sidecar drives one UctSearch
    // and checks the prescribed unit/action. Budget: the same one FdgLab benches search under.
    string probesDir = Arg(args, "--dir") ?? Path.Combine("FdgLab", "probes");
    return await ScenarioProbes.RunAsync(probesDir, GameRunner.LabSearchBudget);
}

// #191 A3 gate metric: real solo-rules games, with the MacroActionGenerator shadow-run at every
// movement decision. Decision-neutral: the solo bot still plays, so games match the benchmark.
static async Task<int> RunFeasibilityProbe(string[] args)
{
    int games = IntArg(args, "--games", 20);
    int seedBase = IntArg(args, "--seed-base", 1000);
    var shadow = new FeasibilityShadow();

    var armyA = Armies.LoadSlot(Arg(args, "--a") ?? Armies.BuiltinSpec);
    var armyB = Armies.LoadSlot(Arg(args, "--b") ?? Armies.BuiltinSpec);

    int faults = 0;
    await Parallel.ForEachAsync(Enumerable.Range(0, games),
        new ParallelOptions { MaxDegreeOfParallelism = Math.Min(16, Environment.ProcessorCount) },
        async (i, _) =>
        {
            GameRecord record = await GameRunner.RunGameAsync(
                GameSpec.TwoPlayer(armyA, armyB, seed: seedBase + i),
                (registry, aiGame) => shadow.Wrap(registry, aiGame.TableState));
            if (record.Result.Outcome == EGameOutcome.Fault) Interlocked.Increment(ref faults);
        });

    double pct = shadow.Fraction * 100.0;
    Console.WriteLine($"games={games} (faults={faults}) activations={shadow.Activations} " +
        $"with_non_hold_candidate={shadow.WithNonHoldCandidate} generator_faults={shadow.GeneratorFaults}");
    Console.WriteLine($"feasibility={pct:F1}% (gate: >= 95%) -> {(pct >= 95.0 ? "PASS" : "FAIL")}");
    return pct >= 95.0 ? 0 : 1;
}

static async Task<int> RunSelfPlay(string[] args)
{
    // #191 step 12b: the C4 regeneration channel plays with a learned leaf evaluator (--evaluator
    // PATH, same flag as bench); absent = the hand-weighted evaluator every earlier run used.
    if (!TryEvaluatorArg(args, out FDG.Ai.Tactician.Search.IPositionEvaluator? evaluator,
            out string? evaluatorLabel))
        return 2;
    var options = new SelfPlayOptions(
        OutDir: Arg(args, "--out") ?? Path.Combine("FdgLab", "data", DateTime.UtcNow.ToString("yyyy-MM-dd")),
        MixPath: Arg(args, "--mix") ?? Path.Combine("FdgLab", "armies", "mix.json"),
        Dop: IntArg(args, "--dop", 12),
        SeedBase: IntArg(args, "--seed-base", 1000),
        GamesPerFile: IntArg(args, "--games-per-file", 200),
        EntitySampleRate: DoubleArg(args, "--entity-sample-rate", 0.05),
        BoundarySampleEvery: IntArg(args, "--boundary-sample-every", 4),
        // null = per game from its profiles (Strategist games get the bench's 900s, step 12b);
        // an explicit --timeout applies to every game.
        WatchdogSeconds: Arg(args, "--timeout") is string t ? int.Parse(t) : null,
        PauseFilePath: Arg(args, "--pause-file"),
        MaxBatches: Arg(args, "--max-batches") is string mb ? int.Parse(mb) : null,
        Evaluator: evaluator,
        EvaluatorLabel: evaluatorLabel);

    // #191 Phase D8: print what the first N seeds would play (level, armies per side) and play nothing -
    // the check on a mix's draw before a multi-day run.
    if (Arg(args, "--sample-only") is string sampleOnly)
        return FdgLab.SelfPlay.PrintSamples(options, int.Parse(sampleOnly));

    return await FdgLab.SelfPlay.RunAsync(options);
}

static double DoubleArg(string[] args, string name, double fallback)
{
    string? raw = Arg(args, name);
    return raw != null && double.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, out double value)
        ? value : fallback;
}

static string? Arg(string[] args, string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

// #191 automated tuning: apply "Name=Value;Name=Value" onto TacticianWeights before any game
// starts (weights are process-global). Invariant culture; any unparseable pair or unknown field
// name is a hard usage error - a silently-skipped override would corrupt a whole tuning campaign.
static bool TryApplyWeights(string[] args)
{
    string? spec = Arg(args, "--weights");
    if (spec == null) return true;
    foreach (string pair in spec.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        int eq = pair.IndexOf('=');
        string name = eq < 0 ? "" : pair[..eq].Trim();
        if (eq < 0
            || !float.TryParse(pair[(eq + 1)..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float value)
            || !FDG.Ai.Tactician.TacticianWeights.TrySet(name, value))
        {
            Console.Error.WriteLine($"--weights: cannot apply '{pair}'. Format is Name=Value with " +
                "Name a public static float field of TacticianWeights.");
            return false;
        }
    }
    return true;
}

static int IntArg(string[] args, string name, int fallback) =>
    int.TryParse(Arg(args, name), out int value) ? value : fallback;

// "solorules" / "tactician" (any case) -> profile; absent -> SoloRules; anything else -> usage error.
/// <summary>
/// #191 B5: the per-game watchdog. A search profile spends 1-2s of wall clock on EVERY activation,
/// so a 2k game of ~100 activations is minutes, not seconds, and the 120s default would kill every
/// game in the cell and report it as a fault. An explicit --timeout still wins.
/// </summary>
static int DefaultWatchdogSeconds(params FDG.Ai.EAiProfile[] profiles) =>
    profiles.Any(p => p is FDG.Ai.EAiProfile.Strategist) ? 900 : 120;

/// <summary>
/// #191 step 10: --search-budget benchmark|interactive. The lab has always benched the 1-2s
/// benchmark budget, but a Strategist against a human plays at Interactive (5-10s, ~4.3x the
/// thinking time per activation at 2k) - so every number before this flag existed measured a
/// deliberately handicapped bot. Worker count stays 4 either way: root parallelism is an ensemble
/// over determinizations, so changing it would measure a different bot rather than a faster one.
/// </summary>
static bool TryBlendArg(string[] args, string flag, out float weight)
{
    weight = 0f;
    if (Arg(args, flag) is not string raw) return true;
    if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out weight) && weight >= 0f && weight <= 1f)
        return true;
    Console.Error.WriteLine($"{flag}: '{raw}' is not a weight in [0, 1].");
    return false;
}

// #191 step 14: --evaluator PATH loads a learned leaf evaluator from the weights JSON that
// FdgLab/python/train.py --export writes. Absent = the hand-weighted evaluator, so every existing
// command line keeps meaning exactly what it meant.
static bool TryEvaluatorArg(string[] args, out FDG.Ai.Tactician.Search.IPositionEvaluator? evaluator,
    out string? label)
{
    evaluator = null;
    label = null;
    string? path = Arg(args, "--evaluator");
    // #191 step 15b: the Strategist's DEFAULT leaf is now the shipped net, so "no flag" no longer
    // means the hand evaluator - `--evaluator hand` is how a run asks for the control arm (the
    // C-gate's B side, and every pre-2026-09-07 bench's bot). Callers pass it explicitly and the
    // engine's env override never touches an explicit choice.
    if (string.Equals(path, "hand", StringComparison.OrdinalIgnoreCase))
    {
        if (Arg(args, "--blend") != null)
        {
            Console.Error.WriteLine("--blend needs a net to blend with; '--evaluator hand' is the control arm.");
            return false;
        }
        evaluator = new FDG.Ai.Tactician.Search.HandWeightedEvaluator();
        label = "hand-weighted (control)";
        return true;
    }
    if (path == null)
    {
        if (Arg(args, "--blend") != null)
        {
            Console.Error.WriteLine("--blend needs --evaluator PATH (it mixes that net with the hand evaluator).");
            return false;
        }
        return true;
    }
    if (!File.Exists(path))
    {
        Console.Error.WriteLine($"--evaluator: no such file '{path}'.");
        return false;
    }
    try
    {
        evaluator = FDG.Ai.Tactician.Search.MlpPositionEvaluator.FromFile(path);
        label = $"MLP from {Path.GetFileName(path)}";
        // #191 C4: --blend W mixes W of the net with (1 - W) of the hand evaluator - the slice's
        // middle arm. Requires --evaluator; W in (0, 1) exclusive, the endpoints are the other arms.
        string? blendRaw = Arg(args, "--blend");
        if (blendRaw != null)
        {
            if (!float.TryParse(blendRaw, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float weight) || !(weight > 0f && weight < 1f))
            {
                Console.Error.WriteLine($"--blend: '{blendRaw}' is not a weight in (0, 1).");
                return false;
            }
            evaluator = new FDG.Ai.Tactician.Search.BlendedPositionEvaluator(evaluator,
                new FDG.Ai.Tactician.Search.HandWeightedEvaluator(), weight);
            label = $"blend {weight:0.##} MLP ({Path.GetFileName(path)}) + {1 - weight:0.##} hand";
        }
        return true;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"--evaluator: {error.Message}");
        return false;
    }
}

static bool TrySearchBudgetArg(string[] args, out FDG.Ai.Tactician.Search.UctOptions? budget,
    out string? label, string flag = "--search-budget")
{
    budget = null;
    label = null;
    string? raw = Arg(args, flag);
    if (raw == null) return true;
    if (SearchBudgets.TryParse(raw, SearchBudgets.DefaultWorkers, out budget, out label)) return true;
    Console.Error.WriteLine($"Unknown {flag} '{raw}'. Known: {SearchBudgets.KnownNames}.");
    return false;
}

static bool TryProfileArg(string[] args, string name, out FDG.Ai.EAiProfile profile)
{
    string? raw = Arg(args, name);
    profile = FDG.Ai.EAiProfile.SoloRules;
    if (raw == null) return true;
    if (Enum.TryParse(raw, ignoreCase: true, out profile)) return true;
    Console.Error.WriteLine($"Unknown AI profile '{raw}' for {name}. Known: " +
        string.Join(", ", Enum.GetNames<FDG.Ai.EAiProfile>()).ToLowerInvariant());
    return false;
}
