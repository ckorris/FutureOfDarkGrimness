using System.Text.Json;
using System.Text.Json.Serialization;
using FDG;
using FDG.Ai;
using FdgLab.Export;

namespace FdgLab;

public sealed class MixEntry
{
    public string Name { get; set; } = "";
    public double Weight { get; set; }
    public string ProfileA { get; set; } = "SoloRules";
    public string ProfileB { get; set; } = "SoloRules";
    // #191 step 12b: what a Strategist in this entry thinks under (SearchBudgets: benchmark |
    // interactive). Null = GameRunner.LabSearchBudget, the same default a bench gets, so a mix
    // that names Strategist without a budget still plays B - before 12b the self-play path never
    // passed a budget at all and every "Strategist" game was silently A-play at the interactive
    // default's cost. Workers default to lobby play's 4 (an ensemble setting, not a speed one).
    public string? SearchBudget { get; set; }
    public int SearchWorkers { get; set; } = SearchBudgets.DefaultWorkers;
    // #191 Phase D (plan sec 11.3): self-play exploration for this entry's Strategists - Dirichlet
    // noise on the root priors every search, and the played edge sampled from the visits in the
    // first sampleRounds rounds. Absent = none (generation 0 and every earlier run).
    public ExploreSpec? Explore { get; set; }

    public bool NamesStrategist =>
        ParseProfile(ProfileA) == EAiProfile.Strategist || ParseProfile(ProfileB) == EAiProfile.Strategist;

    public static EAiProfile ParseProfile(string name) => Enum.Parse<EAiProfile>(name, ignoreCase: true);

    /// <summary>The resolved budget (null = lab default) and the label the game line records.</summary>
    public (FDG.Ai.Tactician.Search.UctOptions? Budget, string Label) ResolveSearchBudget()
    {
        if (SearchBudget == null)
            return (null, NamesStrategist ? "benchmark" : "none");
        if (!SearchBudgets.TryParse(SearchBudget, SearchWorkers, out var budget, out _))
            throw new InvalidOperationException(
                $"mix entry '{Name}': unknown searchBudget '{SearchBudget}'. Known: {SearchBudgets.KnownNames}.");
        return (budget, SearchBudget.Trim().ToLowerInvariant());
    }
}

public sealed class ExploreSpec
{
    public float Epsilon { get; set; } = 0.25f;
    public float Alpha { get; set; } = 0.5f;
    public int SampleRounds { get; set; } = 1;
    public float Temperature { get; set; } = 0.5f;

    public FDG.Ai.Tactician.Search.ExplorationPlan ForGame(int seed) =>
        new(Epsilon, Alpha, SampleRounds, Temperature, seed);
}

public sealed class LevelEntry
{
    public string Panel { get; set; } = "";
    public double Weight { get; set; }
    // #191 Phase D8 (plan sec 11.8): "random" draws the game's lists from the shipped catalog by the game's
    // seed instead of picking a fixed pool.json cell - distinct lists of ONE game system (armies/<System>)
    // and ONE points level, two for 1v1 and four for 2v2, in a drawn order (so the seat is drawn too).
    // pool.json's heldOutLists never appear and its heldOut pairings are redrawn.
    public string? Draw { get; set; }
    public string System { get; set; } = "";
    public string Points { get; set; } = "";
    public string Shape { get; set; } = "1v1";

    public bool IsRandomDraw => string.Equals(Draw, "random", StringComparison.OrdinalIgnoreCase);
    public bool Is2v2 => string.Equals(Shape, "2v2", StringComparison.OrdinalIgnoreCase);
    /// <summary>What the game line records as its level: the panel name, or e.g. "wide-AoF-2k" / "wide-AoF-2v2-2k".</summary>
    public string Label => IsRandomDraw ? $"wide-{System}-{(Is2v2 ? "2v2-" : "")}{Points}" : Panel;
}

public sealed class MixConfig
{
    public List<MixEntry> ProfileMix { get; set; } = new();
    public List<LevelEntry> Levels { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static MixConfig Load(string path)
    {
        MixConfig? config = JsonSerializer.Deserialize<MixConfig>(File.ReadAllText(path), Options);
        if (config == null || config.ProfileMix.Count == 0 || config.Levels.Count == 0)
            throw new InvalidOperationException($"{path}: mix config missing profileMix/levels.");
        // Fail at load, not at the first game that happens to draw the bad entry: profiles must
        // parse, budgets must be known names, and a budget on an entry with no Strategist would be
        // a mix that says B-play and generates A-play.
        foreach (MixEntry entry in config.ProfileMix)
        {
            MixEntry.ParseProfile(entry.ProfileA);
            MixEntry.ParseProfile(entry.ProfileB);
            entry.ResolveSearchBudget();
            if (entry.Explore != null && !entry.NamesStrategist)
                throw new InvalidOperationException(
                    $"{path}: mix entry '{entry.Name}' names explore but neither profile is Strategist.");
            if (entry.Explore is { } explore && (explore.Epsilon is < 0f or > 1f || explore.Alpha <= 0f
                    || explore.Temperature < 0f || explore.SampleRounds < 0))
                throw new InvalidOperationException($"{path}: mix entry '{entry.Name}' has an explore value out of range.");
            if (entry.SearchBudget != null && !entry.NamesStrategist)
                throw new InvalidOperationException(
                    $"{path}: mix entry '{entry.Name}' names searchBudget but neither profile is Strategist.");
            if (entry.SearchWorkers < 1)
                throw new InvalidOperationException($"{path}: mix entry '{entry.Name}': searchWorkers must be >= 1.");
        }
        foreach (LevelEntry level in config.Levels)
        {
            if (level.Draw != null && !level.IsRandomDraw)
                throw new InvalidOperationException($"{path}: level draw '{level.Draw}' is not known (only \"random\").");
            if (!level.IsRandomDraw) continue;
            if (level.Shape is not ("1v1" or "2v2"))
                throw new InvalidOperationException($"{path}: level {level.Label}: shape must be 1v1 or 2v2.");
            int have = Pool.Catalog(level.System, level.Points).Count;
            int need = level.Is2v2 ? 4 : 2;
            if (have < need)
                throw new InvalidOperationException(
                    $"{path}: level {level.Label}: {have} drawable lists under armies/{level.System} at {level.Points}, need {need}.");
        }
        return config;
    }
}

public sealed record SelfPlayOptions(
    string OutDir,
    string MixPath,
    int Dop,
    int SeedBase,
    int GamesPerFile,
    double EntitySampleRate,
    int BoundarySampleEvery, // keep 1 row in N (uniform)
    int? WatchdogSeconds, // null = per game from its profiles (Strategist: the bench's 900s)
    string? PauseFilePath,
    int? MaxBatches = null, // null = run forever (the real launch); set for the verification sample
    // #191 step 12b: the learned leaf evaluator the Strategists play with (--evaluator PATH);
    // null = hand-weighted. Label is what every game line records.
    FDG.Ai.Tactician.Search.IPositionEvaluator? Evaluator = null,
    string? EvaluatorLabel = null);

/// <summary>
/// The C1 self-play driver (#191 campaign step 4): samples (points level, shape, armies, profiles)
/// from a mix config, plays games with <see cref="SelfPlayGameRunner"/>, joins labels at game end,
/// and writes gzipped JSONL in fixed-size batches (schema sec 6). One batch = one file = the unit
/// of crash-tolerant restart: a batch is generated fully in-memory and only written (atomically,
/// via a .tmp rename) once every game in it has finished, so any file present in the output
/// directory without a .tmp sibling is complete and never rewritten.
/// </summary>
public static class SelfPlay
{
    public static async Task<int> RunAsync(SelfPlayOptions options)
    {
        Directory.CreateDirectory(options.OutDir);
        MixConfig mix = MixConfig.Load(options.MixPath);
        IReadOnlyList<Pool.HeldOutEntry> heldOut = Pool.LoadHeldOut() ?? Array.Empty<Pool.HeldOutEntry>();
        string engineCommit = GitCommit("FutureOfDarkGrimness");
        string superCommit = GitCommit(".");

        int startBatch = DetermineStartBatch(options.OutDir, options.SeedBase, options.GamesPerFile);
        Console.WriteLine($"selfplay: starting at batch {startBatch} (seed {options.SeedBase + startBatch * options.GamesPerFile}), " +
            $"{options.GamesPerFile} games/file, DOP {options.Dop}, out={options.OutDir}");

        int batch = startBatch;
        while (options.MaxBatches == null || batch < startBatch + options.MaxBatches)
        {
            int seedStart = options.SeedBase + batch * options.GamesPerFile;
            var overall = System.Diagnostics.Stopwatch.StartNew();
            var completedRows = new System.Collections.Concurrent.ConcurrentBag<ExportRow>();
            var completedEntities = new System.Collections.Concurrent.ConcurrentBag<(int, string, List<float[]>)>();
            // Schema v4 (#191 Phase D): every searched activation's decision record, never subsampled.
            var completedDecisions = new System.Collections.Concurrent.ConcurrentBag<ExportRow>();
            var completedTerrain = new System.Collections.Concurrent.ConcurrentBag<(string, List<float[]>)>();
            var tokenMs = new System.Collections.Concurrent.ConcurrentBag<double>();
            var encoderMs = new System.Collections.Concurrent.ConcurrentBag<double>();
            // #191 step 4 provenance gap: a batch mixes many matchups/profiles (the campaign doc's
            // per-game sampling), so the file HEADER's single profile_a/army_a/etc fields (schema
            // sec 6) can only describe the batch's first game. One "game" record per completed game
            // restores real per-row provenance (G9) without changing the header's documented shape.
            var completedGames = new System.Collections.Concurrent.ConcurrentBag<JsonlGzWriter.GameLine>();
            int played = 0, faults = 0;
            (GameSpec Spec, string Level, bool Shape2v2, string ArmyA, string ArmyB, EAiProfile ProfileA,
                EAiProfile ProfileB, bool EntitySampled, float TotalPoints, string SearchBudget)? firstSample = null;

            await Parallel.ForEachAsync(Enumerable.Range(0, options.GamesPerFile),
                new ParallelOptions { MaxDegreeOfParallelism = options.Dop },
                async (i, ct) =>
                {
                    await PauseGate.WaitWhilePausedAsync(options.PauseFilePath, ct);
                    int seed = seedStart + i;
                    var sample = SampleGame(mix, heldOut, seed, options.EntitySampleRate,
                        options.WatchdogSeconds, options.Evaluator);
                    if (sample == null) return; // every panel cell for the drawn level was held out (should not happen)
                    if (firstSample == null) firstSample = sample;

                    (GameResult result, GameExportState export, IReadOnlyList<PlayerID> slotIds,
                        IReadOnlyList<int> slotTeams) = await SelfPlayGameRunner.RunGameAsync(
                        sample.Value.Spec, sample.Value.EntitySampled, sample.Value.TotalPoints);

                    Interlocked.Increment(ref played);
                    encoderMs.Add(export.EncoderMsMean);
                    if (result.Outcome is EGameOutcome.Fault or EGameOutcome.Disconnect)
                    {
                        Interlocked.Increment(ref faults);
                        return;
                    }

                    int objectiveCount = 5; // overwritten per row from its own objective_count_norm feature below
                    foreach (ExportRow row in export.Rows)
                    {
                        bool sampled = row.Boundary % options.BoundarySampleEvery == 0; // sec 5b uniform subsample
                        if (!sampled && row.Decision == null) continue;
                        objectiveCount = Math.Max(1, (int)Math.Round(row.Features[2] * 5f));
                        int team = slotTeams[row.ActingSlot];
                        int ownSum = 0, bestEnemy = 0;
                        var enemySums = new Dictionary<int, int>();
                        for (int s = 0; s < result.Scores.Count; s++)
                        {
                            int t = slotTeams[s];
                            int score = result.Scores[s].ObjectiveCount;
                            if (t == team) ownSum += score;
                            else enemySums[t] = enemySums.GetValueOrDefault(t) + score;
                        }
                        bestEnemy = enemySums.Count == 0 ? 0 : enemySums.Values.Max();
                        row.ObjDiffNorm = Math.Clamp((ownSum - bestEnemy) / (float)objectiveCount, -1f, 1f);
                        row.RoundsPlayed = result.RoundsPlayed;
                        row.Result = result.Outcome == EGameOutcome.Tie ? 0.5f
                            : result.WinnerPlayers.Contains(slotIds[row.ActingSlot]) ? 1f : 0f;
                        if (sampled) completedRows.Add(row);
                        if (row.Decision != null) completedDecisions.Add(row);
                    }
                    if (export.Terrain != null)
                    {
                        completedTerrain.Add((export.GameId, export.Terrain));
                        tokenMs.Add(export.TokenMsMean);
                    }
                    if (sample.Value.EntitySampled)
                        foreach ((int b, List<float[]> ent) in export.EntityRows)
                            completedEntities.Add((b, export.GameId, ent));

                    completedGames.Add(new JsonlGzWriter.GameLine(export.GameId, seed, sample.Value.Level,
                        sample.Value.Shape2v2 ? "2v2" : "1v1", sample.Value.ArmyA, sample.Value.ArmyB,
                        sample.Value.ProfileA.ToString(), sample.Value.ProfileB.ToString(),
                        result.Outcome.ToString(), result.RoundsPlayed,
                        sample.Value.SearchBudget,
                        // No search in this game means no leaf was consulted; otherwise the run's
                        // own choice, or the shipped default (#191 step 15b - it was "hand" until
                        // 2026-09-07, which is what every v1-v3 file records).
                        sample.Value.SearchBudget == "none" ? "none" : options.EvaluatorLabel ?? "shipped"));
                });

            if (firstSample == null)
            {
                Console.Error.WriteLine("selfplay: no games sampled this batch (mix/pool misconfigured?) - stopping.");
                return 2;
            }

            double encMean = encoderMs.IsEmpty ? 0 : encoderMs.Average();
            var header = new JsonlGzWriter.FileHeader(
                PositionEncoderSchema, engineCommit, superCommit, DateTime.UtcNow.ToString("o"),
                firstSample.Value.ProfileA.ToString(), firstSample.Value.ProfileB.ToString(),
                $"{seedStart}-{seedStart + options.GamesPerFile - 1}",
                firstSample.Value.Shape2v2 ? "2v2" : "1v1", firstSample.Value.Level,
                firstSample.Value.ArmyA, firstSample.Value.ArmyB, false,
                options.EntitySampleRate, 1.0 / options.BoundarySampleEvery, encMean)
            {
                TokenMsMean = tokenMs.IsEmpty ? 0 : tokenMs.Average(),
            };

            string fileName = $"selfplay_{seedStart:D8}-{seedStart + options.GamesPerFile - 1:D8}";
            string written = JsonlGzWriter.Write(options.OutDir, fileName, header, completedRows,
                completedEntities.Select(e => (e.Item1, e.Item2, e.Item3)), completedGames,
                completedDecisions.OrderBy(d => d.GameId, StringComparer.Ordinal).ThenBy(d => d.Boundary),
                completedTerrain.OrderBy(t => t.Item1, StringComparer.Ordinal));

            Console.WriteLine($"batch {batch}: seeds {seedStart}-{seedStart + options.GamesPerFile - 1}: " +
                $"{played} played ({faults} faults), {completedRows.Count} rows, {completedDecisions.Count} decisions -> {written} ({overall.Elapsed.TotalSeconds:F0}s)");
            batch++;
        }

        return 0;
    }

    public static int PrintSamples(SelfPlayOptions options, int count)
    {
        MixConfig mix = MixConfig.Load(options.MixPath);
        IReadOnlyList<Pool.HeldOutEntry> heldOut = Pool.LoadHeldOut() ?? Array.Empty<Pool.HeldOutEntry>();
        for (int i = 0; i < count; i++)
        {
            var sample = SampleGame(mix, heldOut, options.SeedBase + i, 0, options.WatchdogSeconds, null);
            Console.WriteLine(sample == null
                ? $"{options.SeedBase + i}\tNONE"
                : $"{options.SeedBase + i}\t{sample.Value.Level}\t{sample.Value.ArmyA}\t{sample.Value.ArmyB}");
        }
        return 0;
    }

    public const int PositionEncoderSchema = FDG.Ai.Tactician.Learning.PositionEncoder.SchemaVersion;

    private static (GameSpec Spec, string Level, bool Shape2v2, string ArmyA, string ArmyB,
        EAiProfile ProfileA, EAiProfile ProfileB, bool EntitySampled, float TotalPoints, string SearchBudget)? SampleGame(
        MixConfig mix, IReadOnlyList<Pool.HeldOutEntry> heldOut, int seed, double entitySampleRate,
        int? watchdogOverride, FDG.Ai.Tactician.Search.IPositionEvaluator? evaluator)
    {
        var rnd = new Random(seed);
        MixEntry mixEntry = WeightedPick(mix.ProfileMix, e => e.Weight, rnd);
        LevelEntry levelEntry = WeightedPick(mix.Levels, e => e.Weight, rnd);

        Matchup matchup;
        if (levelEntry.IsRandomDraw)
        {
            Matchup? drawn = DrawRandom(levelEntry, heldOut, rnd);
            if (drawn == null) return null;
            matchup = drawn;
        }
        else
        {
            IReadOnlyList<Matchup>? cells = Pool.LoadPanel(levelEntry.Panel);
            if (cells == null || cells.Count == 0) return null;
            List<Matchup> allowed = cells.Where(c => !IsHeldOut(c, heldOut)).ToList();
            if (allowed.Count == 0) return null;
            matchup = allowed[rnd.Next(allowed.Count)];
        }

        bool swap = rnd.NextDouble() < 0.5; // #392/Program.cs lesson: don't always bind profile A to side A
        EAiProfile profileA = MixEntry.ParseProfile(mixEntry.ProfileA);
        EAiProfile profileB = MixEntry.ParseProfile(mixEntry.ProfileB);
        if (swap) (profileA, profileB) = (profileB, profileA);

        bool entitySampled = rnd.NextDouble() < entitySampleRate;
        bool shape2v2 = matchup.SideA.Count > 1 || matchup.SideB.Count > 1;

        List<SlotSpec> BuildSide(IReadOnlyList<string> specs, EAiProfile profile, int team) =>
            specs.Select(spec => Armies.LoadSlot(spec) with { Profile = profile, Team = team }).ToList();

        List<SlotSpec> sideA = BuildSide(matchup.SideA, profileA, 0);
        List<SlotSpec> sideB = BuildSide(matchup.SideB, profileB, 1);
        float totalPoints = sideA.Concat(sideB).Sum(s => s.Army.PointsLimit);

        GameSpec spec = shape2v2
            ? GameSpec.TeamGame(sideA, sideB, seed)
            : GameSpec.TwoPlayer(sideA[0], sideB[0], seed);
        // #191 step 12b: a searching side spends 1-2s per activation, so a Strategist game gets
        // the bench's 900s (Program.DefaultWatchdogSeconds) and a 2v2 twice that; A-play keeps
        // the 120/600 every v1-v3 run used. --timeout overrides all of it.
        (FDG.Ai.Tactician.Search.UctOptions? budget, string budgetLabel) = mixEntry.ResolveSearchBudget();
        if (mixEntry.Explore is { } explore)
        {
            // Seeded by the GAME seed, so a game's exploration replays with it.
            FDG.Ai.Tactician.Search.ExplorationPlan plan = explore.ForGame(seed);
            budget = (budget ?? GameRunner.LabSearchBudget) with { Exploration = plan };
            budgetLabel += " + " + plan.Label;
        }
        int watchdog = watchdogOverride ?? (mixEntry.NamesStrategist ? (shape2v2 ? 1800 : 900) : (shape2v2 ? 600 : 120));
        spec = spec with { WatchdogSeconds = watchdog, SearchBudget = budget, Evaluator = evaluator };

        string armyA = string.Join("+", matchup.SideA.Select(Path.GetFileNameWithoutExtension));
        string armyB = string.Join("+", matchup.SideB.Select(Path.GetFileNameWithoutExtension));
        return (spec, levelEntry.Label, shape2v2, armyA, armyB, profileA, profileB, entitySampled, totalPoints, budgetLabel);
    }

    /// <summary>
    /// D8: distinct lists of one system and level in a drawn order (a partial shuffle), redrawn while the
    /// result is a held-out pairing. Null only if 64 draws in a row were held out (a catalog of two lists
    /// that ARE a held-out pair).
    /// </summary>
    private static Matchup? DrawRandom(LevelEntry level, IReadOnlyList<Pool.HeldOutEntry> heldOut, Random rnd)
    {
        IReadOnlyList<string> catalog = Pool.Catalog(level.System, level.Points);
        int perSide = level.Is2v2 ? 2 : 1;
        if (catalog.Count < perSide * 2) return null;
        for (int attempt = 0; attempt < 64; attempt++)
        {
            List<string> bag = catalog.ToList();
            var picks = new List<string>();
            for (int i = 0; i < perSide * 2; i++)
            {
                int at = rnd.Next(bag.Count);
                picks.Add(bag[at]);
                bag.RemoveAt(at);
            }
            var matchup = new Matchup(picks.Take(perSide).ToList(), picks.Skip(perSide).ToList());
            if (!IsHeldOut(matchup, heldOut)) return matchup;
        }
        return null;
    }

    private static bool IsHeldOut(Matchup m, IReadOnlyList<Pool.HeldOutEntry> heldOut)
    {
        bool SameSet(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
            a.Count == b.Count && a.All(x => b.Any(y => NormalizedPath(x) == NormalizedPath(y)));
        foreach (Pool.HeldOutEntry entry in heldOut)
        {
            if ((SameSet(m.SideA, entry.SideA) && SameSet(m.SideB, entry.SideB))
                || (SameSet(m.SideA, entry.SideB) && SameSet(m.SideB, entry.SideA)))
                return true;
        }
        return false;
    }

    private static string NormalizedPath(string path) => Path.GetFileName(path).Trim().ToLowerInvariant();

    private static T WeightedPick<T>(IReadOnlyList<T> items, Func<T, double> weight, Random rnd)
    {
        double total = items.Sum(weight);
        double roll = rnd.NextDouble() * total;
        double acc = 0;
        foreach (T item in items)
        {
            acc += weight(item);
            if (roll < acc) return item;
        }
        return items[^1];
    }

    // The batch index to resume at: one past the highest complete (non-.tmp) selfplay_* file
    // already in the output directory (schema sec 6 / campaign doc step 4's restart requirement).
    // Only files whose seed range aligns exactly to a gamesPerFile-sized batch count - a directory
    // from a run with a different --games-per-file would otherwise misalign silently.
    private static int DetermineStartBatch(string outDir, int seedBase, int gamesPerFile)
    {
        if (!Directory.Exists(outDir)) return 0;
        int maxBatch = -1;
        foreach (string file in Directory.GetFiles(outDir, "selfplay_*.jsonl.gz"))
        {
            string name = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(file));
            string[] parts = name.Replace("selfplay_", "").Split('-');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int seedStart)
                || !int.TryParse(parts[1], out int seedEnd)) continue;
            if (seedEnd - seedStart + 1 != gamesPerFile || (seedStart - seedBase) % gamesPerFile != 0) continue;
            maxBatch = Math.Max(maxBatch, (seedStart - seedBase) / gamesPerFile);
        }
        return maxBatch + 1;
    }

    private static string GitCommit(string dir)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git", $"-C \"{dir}\" rev-parse HEAD")
            { RedirectStandardOutput = true, UseShellExecute = false };
            using var proc = System.Diagnostics.Process.Start(psi)!;
            string output = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit();
            return output.Length == 0 ? "unknown" : output;
        }
        catch { return "unknown"; }
    }
}
