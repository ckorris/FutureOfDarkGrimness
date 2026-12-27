using System.Diagnostics;
using FDG;
using FDG.Ai;
using FDG.Data;
using FDG.GameModel;
using FDG.Players;
using FDG.SaveLoad;

namespace FdgLab;

/// <summary>
/// Runs one fully in-process AI-vs-AI game (#194): fresh store + bus + server per game, so games are
/// isolated and any number can run concurrently (#193 removed the shared-RNG hazard). Mirrors the
/// proven fresh-game assembly from the engine's DeterminismTests / CliApp.RunAsync, minus stdin.
/// </summary>
public static class GameRunner
{
    /// <param name="registryWrapper">
    /// Optional per-slot registry decorator (#191 A3's feasibility shadow): receives the slot's
    /// built registry and its game view, returns what the controller actually uses. Decision-
    /// neutral wrappers keep games hash-identical.
    /// </param>
    public static async Task<GameRecord> RunGameAsync(GameSpec spec,
        Func<FDG.StageResolution.IStageResolverRegistry, FDGGame_AsLocal, FDG.StageResolution.IStageResolverRegistry>? registryWrapper = null)
    {
        var wall = Stopwatch.StartNew();
        var samples = new List<double>();
        var sampleLock = new object();
        // #191 step 3/5: per-request-type cost, so "where does an activation's policy time go" is a
        // measurement instead of a guess. Always collected (a dictionary add against a ~20ms
        // decision is free); only reported when asked for.
        var byType = new System.Collections.Concurrent.ConcurrentDictionary<string, TimingRegistry.TypeTally>();

        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        var bus = new LabMessageBus();

        // One shared log (slot 0's view - the host broadcasts the same lines to every slot). The
        // tracer, when on, interleaves the log with every position write (#198 divergence hunting);
        // it must attach BEFORE the server constructor creates armies, or it misses the creations.
        List<string>? log = spec.CaptureLog || spec.Trace ? new List<string>() : null;
        var logLock = new object();
        GameTracer? tracer = null;
        if (spec.Trace)
        {
            tracer = new GameTracer();
            tracer.Attach(new TableState(store));
        }

        Action<string>? logSink = log == null ? null : line =>
        {
            lock (logLock) log.Add(line);
            tracer?.AddLog(line);
        };

        var slots = new PlayerSlot[spec.Slots.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            SlotSpec slotSpec = spec.Slots[i];
            // Team=null (the default) means "own team" - every existing 1v1/FFA caller is
            // unaffected; GameSpec.TeamGame stamps real team numbers for grouped-team games.
            slots[i] = new PlayerSlot(i, teamNumber: slotSpec.Team ?? i, new PlayerID(Guid.NewGuid()), slotSpec.Army, store);

            int slot = i; // the decision sink must not capture the shared loop variable
            Action<string>? decisionLog = spec.LogDecisions && log != null
                ? line => { lock (logLock) { log.Add($"[ai {slot}] {line}"); tracer?.AddLog($"[ai {slot}] {line}"); } }
                : null;

            var aiGame = new FDGGame_AsLocal(store, bus);
            var registry = BuildRegistry(slotSpec.Profile, aiGame, slots[i].PlayerID, spec.Seed, i, decisionLog,
            slotSpec.SearchBudget ?? spec.SearchBudget, spec.Evaluator);
            if (registryWrapper != null)
                registry = registryWrapper(registry, aiGame);
            var timed = new TimingRegistry(registry, samples, sampleLock, byType);
            slots[i].AssignPlayerController(new LabPlayerController(
                $"{slotSpec.ArmyLabel} (slot {i})", slots[i].PlayerID, aiGame, timed,
                logSink: i == 0 ? logSink : null));
        }

        var settings = GameSettings.GetDefault();
        settings.RandomnessType = spec.Randomness;
        settings.DiceSeed = spec.Seed;

        var completed = new TaskCompletionSource<GameResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        // #474: an opt-in replay of the game, the same recorder the app uses (openable in its replay viewer).
        FDG.Replay.ReplayRecorder? replay = spec.RecordReplay ? new FDG.Replay.ReplayRecorder() : null;
        var server = new FDGServer(store, bus, settings, slots, replay: replay);
        server.OnGameCompleted += result => completed.TrySetResult(result);

        // Watchdog: a hung game (resolver deadlock, engine bug) must never wedge the fleet. The
        // abandoned game's tasks are simply orphaned - acceptable for a benchmark process, and exactly
        // the leak question the plan's B0 spike measures before search depends on mass simulation.
        Task first = await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(spec.WatchdogSeconds)));
        GameResult result = first == completed.Task
            ? await completed.Task
            : GameResult.ForFault($"watchdog: game exceeded {spec.WatchdogSeconds}s");

        wall.Stop();

        // Map the winning PlayerID back to its slot HERE, while the slots are in scope: PlayerIDs are
        // minted per game, so outside this method the GUID is meaningless (#193's slot-identity rule).
        int? winnerSlot = null;
        if (result.Winner.HasValue)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].PlayerID.Equals(result.Winner.Value)) { winnerSlot = i; break; }
        }

        DecisionStats stats;
        lock (sampleLock) stats = DecisionStats.From(samples);
        IReadOnlyList<string>? capturedLog;
        lock (logLock) capturedLog = log?.ToArray();
        return new GameRecord(spec, result, wall.Elapsed, stats, winnerSlot, capturedLog, tracer?.Entries,
            byType.ToDictionary(kv => kv.Key, kv => (kv.Value.Count, kv.Value.TotalMs)),
            Replay: replay is { Header: not null } ? replay.ExportGzip() : null);
    }

    // The game seed goes in whole; the engine derives the per-player stream by slot ID (#193).
    // searchBudget: the spec's own when it names one (#191 step 10's --search-budget), else the
    // lab default below.
    private static FDG.StageResolution.IStageResolverRegistry BuildRegistry(
        EAiProfile profile, FDGGame_AsLocal aiGame, PlayerID playerID, int seed, int slotID,
        Action<string>? decisionLog, FDG.Ai.Tactician.Search.UctOptions? searchBudget,
        FDG.Ai.Tactician.Search.IPositionEvaluator? evaluator = null) =>
        AiProfileFactory.BuildRegistry(profile, aiGame.TableState, playerID, seed, slotID, decisionLog,
            searchBudget: searchBudget ?? LabSearchBudget, evaluator: evaluator);

    /// <summary>
    /// #191 B5: what a Strategist plays under in the lab - the plan's benchmark budget (1-2s per
    /// activation) rather than the 5-10s it gets against a human, or a 100-game cell would take a
    /// day. Worker count deliberately MATCHES lobby play (4): root parallelism is an ensemble over
    /// determinizations, so changing it would benchmark a different bot than the one that ships.
    /// Games run concurrently on top of this, so keep bench --dop x 4 at or under the core count.
    /// </summary>
    public static FDG.Ai.Tactician.Search.UctOptions LabSearchBudget =>
        FDG.Ai.Tactician.Search.UctOptions.Benchmark with { Workers = 4 };
}
