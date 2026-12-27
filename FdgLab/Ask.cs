using FDG;
using FDG.Ai;
using FDG.Ai.Tactician.Search;
using FDG.Data;
using FDG.SaveLoad;
using FDG.Simulation;

namespace FdgLab;

/// <summary>
/// #474 decision review: ask the Strategist's search about ONE position at several search efforts and print what
/// it would play at each, with the root table behind the choice. The position is a save cut from a replay at a
/// "ChooseUnitToActivateRequest" step (<c>FdgRaylib --replay F --dump</c> lists the steps, <c>--at N --make-save S</c>
/// cuts one) - the boundary <c>StrategistActivationResolver</c> snapshots at.
/// Per effort: the play chosen, then the most-visited root edges with visits, backed-up value and the scorer's
/// prior. The edge with the highest prior is what the scorer alone ranks first, so "prior says X, 48 iterations
/// play X, 192 play Y" is the search talking itself out of the scorer's move.
/// Fixed iteration counts, no clock: the same save and seed print the same table on any machine.
/// <c>--budget interactive</c> adds one search under the shipping clock budget and the iterations it bought.
/// </summary>
public static class Ask
{
    public static async Task<int> RunAsync(string[] args)
    {
        string? savePath = args.FirstOrDefault(a => !a.StartsWith("--") && a.EndsWith(".fdgsave"));
        if (savePath == null || !File.Exists(savePath))
        {
            Console.Error.WriteLine("ask needs a .fdgsave path. See 'fdglab' for usage.");
            return 2;
        }
        int[] rungs = (Value(args, "--iters") ?? "48,192")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse).ToArray();
        int seeds = int.TryParse(Value(args, "--seeds"), out int s) ? Math.Max(1, s) : 1;
        int top = int.TryParse(Value(args, "--top"), out int t) ? t : 6;
        bool brief = args.Contains("--brief");
        bool branches = args.Contains("--branches");
        // --budget interactive|benchmark: also ask under that CLOCK budget (what a real game runs) and report the
        // iterations it bought. Not reproducible: the count depends on the box and on what else is running.
        string? clock = Value(args, "--budget");
        bool hand = string.Equals(Value(args, "--evaluator"), "hand", StringComparison.OrdinalIgnoreCase);
        IPositionEvaluator evaluator = hand ? new HandWeightedEvaluator() : AiProfileFactory.DefaultStrategistLeaf;

        FDG.Ai.Tactician.PlanOptions? plan = null;
        if (Value(args, "--plan") is string planRaw && (plan = FDG.Ai.Tactician.PlanOptions.Parse(planRaw)) == null)
        {
            Console.Error.WriteLine($"--plan: '{planRaw}' is not PRIOR[,FOCUS[,LEAF]].");
            return 2;
        }
        if (plan != null) Console.WriteLine(plan);
        if (Value(args, "--map") is string mapUnit)
        {
            PrintMap(GameSaveSerializer.Load(File.ReadAllText(savePath)), mapUnit, !args.Contains("--no-route-units"));
            return 0;
        }
        if (args.Contains("--moves"))
        {
            PrintMoves(GameSaveSerializer.Load(File.ReadAllText(savePath)), !args.Contains("--no-route-units"));
            return 0;
        }
        if (args.Contains("--board"))
        {
            PrintBoard(GameSaveSerializer.Load(File.ReadAllText(savePath)));
            return 0;
        }
        GameDataStore store = GameSaveSerializer.Load(File.ReadAllText(savePath));
        string snapshot = SimulationService.Snapshot(store);
        Console.WriteLine($"ask {Path.GetFileName(savePath)} | leaf: {(hand ? "hand" : "shipped net")} | " +
                          $"{SearchBudgets.DefaultWorkers} workers | {seeds} seed(s) per effort");

        foreach (int iterations in rungs)
        {
            for (int rep = 0; rep < seeds; rep++)
            {
                SearchResult result = await UctSearch.RunAsync(snapshot, UctOptions.Benchmark with
                {
                    Workers = SearchBudgets.DefaultWorkers,
                    Iterations = iterations,
                    RootSeed = 4242 + rep,
                    Plan = plan, RouteAroundUnits = !args.Contains("--no-route-units"),
                }, evaluator);
                if (result.Choice is not { } choice)
                {
                    Console.WriteLine($"  iters {iterations,4} seed {rep}: no choice ({result.Note})");
                    continue;
                }
                RootEdgeStat? priorBest = result.Root.OrderByDescending(e => e.Prior).FirstOrDefault();
                Console.WriteLine($"  iters {iterations,4} seed {rep}: plays [{UnitName(store, choice)}] {choice.Label}" +
                                  $"  ({choice.Visits} visits, value {choice.Value:F3}, depth {result.MaxDepth}, {result.Nodes} nodes)" +
                                  (priorBest != null && !ReferenceEquals(priorBest, choice) && priorBest.Label != choice.Label
                                      ? $"  | scorer's first: [{UnitName(store, priorBest)}] {priorBest.Label}"
                                      : "  | = scorer's first"));
                if (brief) continue;
                foreach (RootEdgeStat edge in result.Root.OrderByDescending(e => e.Visits).Take(top))
                    Console.WriteLine($"        {edge.Visits,6} visits  value={edge.Value:F3}  prior={edge.Prior:F3}  " +
                                      $"[{UnitName(store, edge)}] {edge.Label}");
                if (branches) PrintBranches(store, result);
            }
        }
        if (clock != null)
        {
            UctOptions timed = string.Equals(clock, "interactive", StringComparison.OrdinalIgnoreCase)
                ? UctOptions.Interactive : UctOptions.Benchmark;
            SearchResult result = await UctSearch.RunAsync(snapshot,
                timed with { Workers = SearchBudgets.DefaultWorkers, RootSeed = 4242, Plan = plan, RouteAroundUnits = !args.Contains("--no-route-units") }, evaluator);
            string play = result.Choice is { } c ? $"[{UnitName(store, c)}] {c.Label}" : $"no choice ({result.Note})";
            Console.WriteLine($"  clock {clock}: plays {play}  ({result.Iterations} iterations over {result.Workers} workers, " +
                              $"{result.ElapsedMs} ms of {result.BudgetMs} ms, {result.RootUnits} root units, " +
                              $"depth {result.MaxDepth}, {result.Nodes} nodes)");
            if (!brief)
                foreach (RootEdgeStat edge in result.Root.OrderByDescending(e => e.Visits).Take(top))
                    Console.WriteLine($"        {edge.Visits,6} visits  value={edge.Value:F3}  prior={edge.Prior:F3}  " +
                                      $"[{UnitName(store, edge)}] {edge.Label}");
        }
        return 0;
    }

    // Name plus where the unit stands: two units of one kind are otherwise indistinguishable in the table.
    private static string UnitName(GameDataStore store, RootEdgeStat edge) =>
        edge.Prescription.Unit is { } unit ? UnitName(store, unit) : "?";

    private static string UnitName(GameDataStore store, DataReference unit)
    {
        UnitData data = store.GetDataBinding<UnitData>(unit).GetValue();
        var alive = data.Models.Where(m => m.GetIsAlive()).ToList();
        return alive.Count == 0
            ? data.Name
            : $"{data.Name} @({alive.Average(m => m.Position.x):F0},{alive.Average(m => m.Position.z):F0})";
    }

    // --branches: every root unit and every candidate enumerated under it, visited or not - what the scorer
    // offered the search, as opposed to what the search opened.
    private static void PrintBranches(GameDataStore store, SearchResult result)
    {
        foreach (RootUnitStat branch in result.RootBranches.OrderByDescending(b => b.Prior))
        {
            Console.WriteLine($"      unit prior={branch.Prior:F3} visits={branch.Visits,4}  [{UnitName(store, branch.Unit)}]" +
                              (branch.Edges.Count == 0 ? "  (not widened to)" : ""));
            foreach (RootCandidateStat edge in branch.Edges.OrderByDescending(e => e.Prior))
                Console.WriteLine($"          prior={edge.Prior:F3} visits={edge.Visits,4} value={edge.Value:F3}" +
                                  $"{(edge.Closed ? " CLOSED" : "")}  {edge.Label}");
        }
    }

    // --moves: no search - every unactivated unit's generated candidates (unpruned), with the feasibility grade,
    // where the move ends and the longest single model move. For reading what the generator could build.
    private static void PrintMoves(GameDataStore store, bool routeAroundUnits)
    {
        var table = new TableState(store);
        var evaluator = new FDG.Rules.Dispatch.RuleEvaluator(new ProbabilisticDiceRoller());
        var markers = FDG.Ai.Tactician.TacticalAnalysis.ProjectObjectives(table).Select(p => p.Objective).ToList();
        foreach (ArmyData army in store.GetAllValues<ArmyData>())
            foreach (DataBinding<UnitData> binding in army.UnitBindings)
                foreach (var m in binding.GetValue().Models.Where(m => m.GetIsAlive()))
                    Console.WriteLine($"  model {binding.GetValue().Name,-16} owner {army.PlayerID.ID.ToString()[..4]} " +
                                      $"({m.Position.x,5:F1},{m.Position.z,5:F1}) r {m.BaseShape.CircumscribedRadiusInches:F2}");
        foreach (ArmyData army in store.GetAllValues<ArmyData>())
        {
            foreach (DataBinding<UnitData> binding in army.UnitBindings)
            {
                UnitData unit = binding.GetValue();
                var alive = unit.Models.Where(m => m.GetIsAlive()).ToList();
                if (alive.Count == 0 || !unit.GetIsOnBattlefield()
                    || unit.Tokens.HasToken(FDG.Rules.Foundation.TokenType.ActivatedThisRound)) continue;
                Console.WriteLine($"{unit.Name} @({alive.Average(m => m.Position.x):F1},{alive.Average(m => m.Position.z):F1})");
                if (FDG.Ai.Tactician.PlainCases.AuditStalls(table, evaluator, binding, null, routeAroundUnits) is { } stalls)
                    Console.WriteLine("    " + stalls);
                foreach (var candidate in FDG.Ai.Tactician.MacroActionGenerator.Enumerate(evaluator, table, binding,
                             candidateBudget: 1000, routeAroundUnits: routeAroundUnits))
                {
                    float longest = 0f;
                    foreach (var entry in candidate.Move)
                    {
                        float walked = 0f;
                        Position at = entry.Model.GetValue().Position;
                        foreach (Position next in entry.Positions)
                        {
                            walked += MathF.Sqrt((next.x - at.x) * (next.x - at.x) + (next.z - at.z) * (next.z - at.z));
                            at = next;
                        }
                        longest = Math.Max(longest, walked);
                    }
                    Console.WriteLine($"    {candidate.Feasibility,-13} end ({candidate.ProjectedCentroid.x,5:F1},{candidate.ProjectedCentroid.z,5:F1}) " +
                                      $"walk {longest,4:F1}  {candidate.ActionType,-7} {candidate.Rationale}" +
                                      string.Concat(markers.Where(o => candidate.Move.Count > 0
                                              && FDG.Ai.Tactician.TacticalAnalysis.MinEndBaseEdgeDistanceToPoint(candidate.Move, o.Position)
                                                  <= FDG.Ai.Tactician.TacticalAnalysis.ObjectiveSeizureRadiusInches)
                                          .Select(o => $" on=({o.Position.x:F0},{o.Position.z:F0})")));
                }
            }
        }
    }

    // --map UNIT[:N]: a text picture of the table, 1in per character, north (z=0) at the top. '#' impassible,
    // '~' difficult, 'e'/'f' enemy/friendly models of the named unit's owner, 'U' the unit, 'M' markers, and the
    // lead model's path for each objective candidate as its letter (listed below the map). For reading routes.
    private static void PrintMap(GameDataStore store, string spec, bool routeAroundUnits)
    {
        var table = new TableState(store);
        var evaluator = new FDG.Rules.Dispatch.RuleEvaluator(new ProbabilisticDiceRoller());
        string wanted = spec.Split(':')[0];
        int nth = spec.Contains(':') ? int.Parse(spec.Split(':')[1]) : 0;
        var matches = store.GetAllValues<ArmyData>().SelectMany(a => a.UnitBindings)
            .Where(b => b.GetValue().Name == wanted && b.GetValue().Models.Any(m => m.GetIsAlive())
                        && !b.GetValue().Tokens.HasToken(FDG.Rules.Foundation.TokenType.ActivatedThisRound)).ToList();
        if (nth >= matches.Count) { Console.WriteLine($"no unactivated living unit '{wanted}' #{nth}"); return; }
        DataBinding<UnitData> binding = matches[nth];
        UnitData unit = binding.GetValue();
        const int W = 72, H = 48;
        var grid = new char[H, W];
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++) grid[z, x] = '.';
        void Put(float x, float z, char c, bool force = true)
        {
            int cx = (int)x, cz = (int)z;
            if (cx < 0 || cx >= W || cz < 0 || cz >= H) return;
            if (force || grid[cz, cx] == '.') grid[cz, cx] = c;
        }
        foreach (var piece in table.Terrain.Objects)
        {
            bool imp = piece.TerrainType.HasFlag(ETerrainType.Impassible), dif = piece.TerrainType.HasFlag(ETerrainType.Difficult);
            if (!imp && !dif) continue;
            for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
            {
                var c = new Float2(x + 0.5f, z + 0.5f);
                if (piece.Shape.DoesPathIntersectZone(c, c, 0.01f)) grid[z, x] = imp ? '#' : '~';
            }
        }
        var candidates = FDG.Ai.Tactician.MacroActionGenerator.Enumerate(evaluator, table, binding,
            candidateBudget: 1000, routeAroundUnits: routeAroundUnits).Where(c => c.TargetObjective != null).ToList();
        var legend = new List<string>();
        for (int i = 0; i < candidates.Count && i < 26; i++)
        {
            char letter = (char)('a' + i);
            var c = candidates[i];
            var lead = c.Move.Where(e => e.Positions.Count > 0)
                .OrderBy(e => { var q = e.Positions[^1]; var o = c.TargetObjective!.Position; return (q.x - o.x) * (q.x - o.x) + (q.z - o.z) * (q.z - o.z); })
                .FirstOrDefault();
            if (lead != null)
            {
                Position at = lead.Model.GetValue().Position;
                foreach (Position next in lead.Positions)
                {
                    float d = MathF.Sqrt((next.x - at.x) * (next.x - at.x) + (next.z - at.z) * (next.z - at.z));
                    int n = Math.Max(1, (int)(d * 2));
                    for (int k = 1; k <= n; k++) Put(at.x + (next.x - at.x) * k / n, at.z + (next.z - at.z) * k / n, letter, force: false);
                    at = next;
                }
            }
            legend.Add($"  {letter}  {c.Feasibility,-13} end ({c.ProjectedCentroid.x:F1},{c.ProjectedCentroid.z:F1})  {c.ActionType,-7} {c.Rationale}");
        }
        foreach (ArmyData army in store.GetAllValues<ArmyData>())
            foreach (DataBinding<UnitData> other in army.UnitBindings)
                foreach (var m in other.GetValue().Models.Where(m => m.GetIsAlive()))
                {
                    if (!other.GetValue().GetIsOnBattlefield()) continue;
                    char c = ReferenceEquals(other.GetValue(), unit) ? 'U'
                        : FDG.Ai.Tactician.TacticalAnalysis.AreAllied(table, unit.PlayerID, army.PlayerID) ? 'f' : 'e';
                    int r = (int)MathF.Max(0f, m.BaseShape.CircumscribedRadiusInches - 0.5f);
                    for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++)
                        if (dx * dx + dz * dz <= r * r + 1) Put(m.Position.x + dx, m.Position.z + dz, c);
                }
        foreach (var projection in FDG.Ai.Tactician.TacticalAnalysis.ProjectObjectives(table))
            Put(projection.Objective.Position.x, projection.Objective.Position.z, 'M');
        Console.WriteLine($"{unit.Name} (U), route around units: {routeAroundUnits}");
        Console.WriteLine("    " + string.Concat(Enumerable.Range(0, W).Select(x => x % 10 == 0 ? (char)('0' + x / 10) : ' ')));
        for (int z = 0; z < H; z++)
            Console.WriteLine($"{z,3} " + new string(Enumerable.Range(0, W).Select(x => grid[z, x]).ToArray()));
        foreach (string line in legend) Console.WriteLine(line);
    }

    // --board: no search - the round, every marker with its owner, and every unit of every player with
    // where it stands, what is left of it, and the marker job the plan layer would give it (#191).
    private static void PrintBoard(GameDataStore store)
    {
        var table = new TableState(store);
        var evaluator = new FDG.Rules.Dispatch.RuleEvaluator(new ProbabilisticDiceRoller());
        var slots = store.GetAllValues<FDG.Players.PlayerSlotInfo>().OrderBy(info => info.SlotID).ToList();
        string Slot(PlayerID? id) => id is { } p && slots.FirstOrDefault(i => i.PlayerID.Equals(p)) is { } info
            ? $"slot {info.SlotID}" : "nobody";
        Console.WriteLine($"round {table.Progress.RoundCount ?? 0} of {table.Progress.TotalRounds}");
        foreach (var projection in FDG.Ai.Tactician.TacticalAnalysis.ProjectObjectives(table))
            Console.WriteLine($"  marker ({projection.Objective.Position.x:F0},{projection.Objective.Position.z:F0})  " +
                              $"owner {Slot(projection.Objective.OwnerID)}  if the round ended now: {Slot(projection.ProjectedOwner)}");
        foreach (var info in slots)
        {
            Console.WriteLine($"  slot {info.SlotID} (team {info.TeamNumber})");
            FDG.Ai.Tactician.JobPlan jobs = FDG.Ai.Tactician.JobPlan.Build(table, evaluator, info.PlayerID);
            foreach (ArmyData army in store.GetAllValues<ArmyData>())
            {
                if (!army.IsOwnedBy(info.PlayerID)) continue;
                foreach (DataBinding<UnitData> binding in army.UnitBindings)
                {
                    UnitData unit = binding.GetValue();
                    var alive = unit.Models.Where(m => m.GetIsAlive()).ToList();
                    if (alive.Count == 0) { Console.WriteLine($"    {unit.Name,-28} dead"); continue; }
                    FDG.Ai.Tactician.UnitJob job = jobs.JobOf(unit);
                    string jobText = job.Objective == null ? "-"
                        : $"{job.Kind} ({job.Objective.Position.x:F0},{job.Objective.Position.z:F0}) {job.Rounds:F1} rounds";
                    string state = (unit.GetIsOnBattlefield() ? "" : " off-table")
                        + (unit.Tokens.HasToken(FDG.Rules.Foundation.TokenType.ActivatedThisRound) ? " activated" : "")
                        + (unit.Tokens.HasToken(FDG.Rules.Foundation.TokenType.Shaken) ? " shaken" : "");
                    Console.WriteLine($"    {unit.Name,-28} @({alive.Average(m => m.Position.x),3:F0},{alive.Average(m => m.Position.z),3:F0})  " +
                                      $"{alive.Count}/{unit.Models.Count()} models {unit.RemainingWounds:F0} wounds  job: {jobText}{state}");
                }
            }
        }
    }

    private static string? Value(string[] args, string flag)
    {
        int i = Array.IndexOf(args, flag);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
