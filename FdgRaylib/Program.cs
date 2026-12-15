using FdgRaylib.Analytics;
using System.Text.Json;
using FdgRaylib.Cli;
using FdgRaylib.Config;
using FdgRaylib.Import;
using FdgRaylib.ListServer;
using FdgRaylib.Rendering;
using FdgRaylib.Rendering.Replays;
using FDG;
using FDG.ArmyBuilding;
using FDG.Data;
using FDG.GameModel;
using FDG.Network.Connection;
using FDG.Network.Connection.Lobby;
using FDG.Presentation;
using FDG.Replay;
using FDG.Rules.Serialization;
using FDG.SaveLoad;
using FdgRaylib.SaveLoad;
using TinyDialogsNet;

string crashLogPath = Path.Combine(AppContext.BaseDirectory, "crash.log");

void WriteCrash(string source, object? exObj)
{
    string text = $"=== {DateTime.Now:O}  {source} ===\n{exObj}\n\n";
    Console.Error.WriteLine(text);
    try { File.AppendAllText(crashLogPath, text); } catch { /* best-effort */ }
}

// #452: every game leaves a .fdgreplay. The mode wiring below points currentReplay at the running game's
// recording (the lobby's, a --scenario server's, or the headless CliApp's); every exit path - game over, the
// escape menu, closing the window, a headless run finishing, a crash - calls WriteReplayIfAny, and ReplaySave
// writes each recording to one file however many of those paths see it. --replay-out overrides the folder.
Func<IReplaySource?> currentReplay = () => null;
string replayDirectory = ReplaySave.DirectoryPath;
string? WriteReplayIfAny()
{
    try { return ReplaySave.TryWrite(currentReplay(), DateTime.UtcNow, replayDirectory); }
    catch { return null; /* best-effort: never let the replay turn an exit into a crash */ }
}

AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    // The process is going down: save the game so far first (best effort), then report the crash.
    // TaskScheduler.UnobservedTaskException below is not fatal - the game carries on - so it doesn't write.
    WriteReplayIfAny();
    WriteCrash("AppDomain.UnhandledException", e.ExceptionObject);
};

TaskScheduler.UnobservedTaskException += (_, e) =>
{
    WriteCrash("TaskScheduler.UnobservedTaskException", e.Exception);
    e.SetObserved();
};

// --field-harness (#162): offscreen GPU-vs-CPU field pixel diff. Hidden GL window, no game, exits with
// 0 iff every synthetic scene matches the CPU reference renderer within tolerance.
if (args.Contains("--field-harness"))
{
    Environment.Exit(FdgRaylib.Rendering.TacticalOverlay.FieldHarness.Run());
}

// #310: every install gets a config file (player name + the last hosted game's settings). Created with
// defaults on first run; best-effort, so a read-only home directory just means nothing is remembered.
UserConfig.EnsureExists();
// #412: the Options panel's saved display/audio settings.
FdgRaylib.Rendering.ViewSettings.Load(UserConfig.Current.View);

// --menu-preview <out.png> [WxH] [menu|privacy|options|host|join] [seed] [t=SECONDS] (#448): the main menu rendered
// offscreen from a hidden window (war table + real ImGui menu), written to a PNG, then exit. The seed picks
// the army pairing (default 1) and t the moment of its battle (default HoloDirector.StillMoment: everyone
// who advances has arrived, fighting, measuring, camera on the overview), so a preview is reproducible. `bench` also times the live
// background per frame. No analytics, no network, no settings saved.
int menuPreviewIdx = Array.IndexOf(args, "--menu-preview");
if (menuPreviewIdx >= 0)
{
    if (menuPreviewIdx + 1 >= args.Length)
    {
        Console.Error.WriteLine("--menu-preview needs an output path: --menu-preview out.png [1920x1080] [menu|privacy|options|host|join] [seed] [t=SECONDS]");
        Environment.Exit(2);
    }
    int previewW = 1920, previewH = 1080;
    string previewState = "menu";
    int previewSeed = 1;
    float previewTime = FdgRaylib.Rendering.MenuBackground.HoloDirector.StillMoment;
    bool previewBench = false;
    foreach (string extra in args.Skip(menuPreviewIdx + 2).TakeWhile(a => !a.StartsWith("--")))
    {
        string[] dims = extra.Split('x');
        if (dims.Length == 2 && int.TryParse(dims[0], out int pw) && int.TryParse(dims[1], out int ph))
            (previewW, previewH) = (pw, ph);
        else if (extra == "bench")
            previewBench = true;
        else if (int.TryParse(extra, out int seed))
            previewSeed = seed;
        else if (extra.StartsWith("t=") && float.TryParse(extra[2..], System.Globalization.NumberStyles.Float,
                     System.Globalization.CultureInfo.InvariantCulture, out float t))
            previewTime = t;
        else
            previewState = extra;
    }
    Environment.Exit(FdgRaylib.Rendering.MenuBackground.MenuPreview.Run(args[menuPreviewIdx + 1], previewW, previewH, previewState, previewSeed, previewTime, previewBench));
}

bool headless = args.Contains("--headless");

// #354: let army load see the CURRENT rulebook, not just the frozen copy a saved .fdgarmy embeds, so a
// list saved before a rule was implemented picks that rule up instead of silently fielding nothing.
// Installed in every mode - this is army data, not a UI concern.
FdgRaylib.Import.BundledBookRulebook.Install();

// #168: in any windowed mode, collect the engine's rule-load warnings for the in-game log (they fire
// before the log exists and would otherwise only reach stdout, invisible in a GUI session). Headless
// keeps the channel's plain stdout fallback that automated runs grep.
if (!headless)
{
    FdgRaylib.Rendering.RuleLoadWarnings.Install();
}

// --trace-rules (#163): narrate every live rule hook evaluation (fired / condition failed / suppressed /
// ability offered) through the Debug log channel — printed as [LOG] lines headless, shown in the GUI
// console's Debug view. The GUI Debug toggle flips the same switch at runtime.
if (args.Contains("--trace-rules"))
{
    FDG.Rules.Dispatch.RuleTrace.Enabled = true;
}

// --slow [ms]  — pause N milliseconds before each resolver call (default 1500ms)
int slowDelayMs = 0;
int slowIdx = Array.IndexOf(args, "--slow");
if (slowIdx >= 0)
    slowDelayMs = slowIdx + 1 < args.Length && int.TryParse(args[slowIdx + 1], out int ms) ? ms : 1500;

// --seed <int> (#193): seeds the whole game — dice, decisive rolls, objective auto-placement, and each
// AI player's own stream. Same seed + same build => identical game. Overrides a seed saved in a scenario.
int? diceSeed = null;
int seedIdx = Array.IndexOf(args, "--seed");
if (seedIdx >= 0 && seedIdx + 1 < args.Length && int.TryParse(args[seedIdx + 1], out int parsedSeed))
    diceSeed = parsedSeed;

// --ai-profile <solorules|tactician> (#191): which AI drives the computer slots on the headless and
// scenario paths (lobby AI selection is a later slice, plan A6). Default: solo-rules.
var aiProfile = FDG.Ai.EAiProfile.SoloRules;
int profileIdx = Array.IndexOf(args, "--ai-profile");
if (profileIdx >= 0 && profileIdx + 1 < args.Length)
{
    if (!Enum.TryParse(args[profileIdx + 1], ignoreCase: true, out aiProfile))
    {
        Console.Error.WriteLine($"Unknown --ai-profile '{args[profileIdx + 1]}'. Known: " +
            string.Join(", ", Enum.GetNames<FDG.Ai.EAiProfile>()).ToLowerInvariant());
        Environment.Exit(2);
    }
}

// --replay-out <dir> (#452): write this run's replay there instead of Replays/ beside the executable - for
// scripts and tests that want the file somewhere known.
int replayOutIdx = Array.IndexOf(args, "--replay-out");
if (replayOutIdx >= 0 && replayOutIdx + 1 < args.Length)
    replayDirectory = Path.GetFullPath(args[replayOutIdx + 1]);

// --no-replay (#457): run a headless game unrecorded - no recorder, no .fdgreplay - for batch runs where throughput
// matters more than a replay (recording costs ~0.75 ms a decision plus ~0.2 s to write the file). The GUI always records.
bool recordReplay = !args.Contains("--no-replay");
if (!recordReplay && !headless)
{
    Console.Error.WriteLine("--no-replay is for headless runs (--headless); the GUI always records.");
    Environment.Exit(2);
}

// The flag's file arguments from startIdx up to the next --flag (#375: the supplement CLI flags take
// one or more supplement files).
static List<string> TrailingPaths(string[] args, int startIdx)
{
    List<string> paths = new();
    for (int i = startIdx; i < args.Length && !args[i].StartsWith("--"); i++)
        paths.Add(args[i]);
    return paths;
}

// --import-opr <in.json> <out.fdgbook> [supplement.json ...]  (#153 P0b): one-time OnePageRules Army
// Forge JSON → .fdgbook snapshot, via the engine importer. Data is OPR's, used under CC-BY-SA (stamped
// on the book). Optional supplements embed curated rule definitions the book references (see
// --apply-rules); multiple files merge later-wins by name (#375).
int importIdx = Array.IndexOf(args, "--import-opr");
if (importIdx >= 0 && importIdx + 2 < args.Length)
{
    string inJson = args[importIdx + 1];
    string outPath = args[importIdx + 2];
    BookFile book = OprBookImporter.Import(File.ReadAllText(inJson),
        source: "OnePageRules - Army Forge (army-forge.onepagerules.com)",
        license: "CC-BY-SA 4.0",
        warn: msg => Console.WriteLine($"  {msg}"));
    // #437: an Army Forge parent entry (OPR 3.6's 0-unit "Wormhole Daemons" / "Rift Daemons") is not a book - writing
    // it would put an empty faction in the Forge list. Skipped, exit 0, so a bake loop over a snapshot folder simply
    // passes over it.
    if (OprBookImporter.IsParentEntry(book))
    {
        Console.WriteLine($"Skipped '{book.Name}' {book.Version}: an Army Forge parent entry (no units, no spells) - nothing written.");
        return;
    }
    var importSupplementPaths = TrailingPaths(args, importIdx + 3);
    if (importSupplementPaths.Count > 0)
    {
        var supplement = RuleSupplementSet.LoadMerged(importSupplementPaths);
        var embedded = BookRuleSupplement.Apply(book, supplement, msg => Console.WriteLine($"  {msg}"));
        Console.WriteLine($"  supplement: embedded {embedded.Count} rule definitions ({string.Join(", ", embedded)})");
    }
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
    File.WriteAllText(outPath, JsonSerializer.Serialize(book, RuleJson.Options));
    Console.WriteLine($"Imported '{book.Name}' {book.Version}: {book.Units.Count} units, {book.Spells.Count} spells -> {outPath}");
    return;
}

// --import-army <share-link-or-id> <out.fdgarmy>  (#241): fetch an Army Forge share list and write a
// playable army file (same pipeline as the Forge screen's Import Link button). Refuses on an OPR
// version / game-system mismatch. Exit 0 on success, 1 on any failure.
int importArmyIdx = Array.IndexOf(args, "--import-army");
if (importArmyIdx >= 0 && importArmyIdx + 2 < args.Length)
{
    try
    {
        var outcome = FdgRaylib.Import.ArmyForgeShareService
            .FetchAndImportAsync(args[importArmyIdx + 1]).GetAwaiter().GetResult();
        foreach (string w in outcome.Result.Warnings) Console.WriteLine($"  warning: {w}");
        foreach (string e in outcome.Result.ListErrors) Console.WriteLine($"  Army Forge list error: {e}");
        if (outcome.InertRules.Count > 0)
            Console.WriteLine($"  not enforced by engine: {string.Join(", ", outcome.InertRules)}");

        // #241 v2: pricing reconciliation - our ListCompiler vs Army Forge (a #218/#219 detector).
        if (outcome.ForgeSession is { } session)
        {
            foreach ((string name, int pts) in session.ExcludedUnits)
                Console.WriteLine($"  excluded (not in bundled book): {name} ({pts} pts)");
            foreach ((string name, int ours, int theirs) in session.UnitPointsDeltas)
                Console.WriteLine($"  base cost drift: {name} - bundled book {ours} pts, Army Forge {theirs} pts");
            // #438 D3: the picks our compiler could not land (Army Forge bills them; we apply and charge nothing).
            foreach (UnappliedReplace unapplied in session.UnappliedReplaces)
                Console.WriteLine($"  not applied: {unapplied.Message}");
            if (session.UnpricedUpgradeCount > 0)
                Console.WriteLine($"  {session.UnpricedUpgradeCount} selected upgrade(s) have no published " +
                    "Army Forge price - our total counts them as free (#219)");
            Console.WriteLine(session.OurTotalPoints == session.TheirTotalPoints
                ? $"  points check: OK ({session.OurTotalPoints} pts both ways)"
                : $"  points check: our Forge {session.OurTotalPoints} pts vs Army Forge " +
                  $"{session.TheirTotalPoints} pts" +
                  (session.UnpricedUpgradeCount > 0 ? " (expected - unpriced upgrades above)" : ""));
        }

        string outArmyPath = args[importArmyIdx + 2];
        if (Path.GetExtension(outArmyPath) != ArmyListFile.EXTENSION_WITH_PERIOD)
            outArmyPath = Path.ChangeExtension(outArmyPath, ArmyListFile.EXTENSION_WITH_PERIOD);
        string? outArmyDir = Path.GetDirectoryName(Path.GetFullPath(outArmyPath));
        if (!string.IsNullOrEmpty(outArmyDir)) Directory.CreateDirectory(outArmyDir);
        File.WriteAllText(outArmyPath, JsonSerializer.Serialize(outcome.Result.Army, RuleJson.Options));
        Console.WriteLine($"Imported '{outcome.Result.Army.Name}' ({outcome.Result.Army.Faction}): " +
            $"{outcome.Result.Army.Units.Count} units, {outcome.Result.Army.TotalPoints} pts -> {outArmyPath}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Import failed: {ex.Message}");
        Environment.Exit(1);
    }
    return;
}

// --import-book <book.fdgbook | dir>  (#219): refresh the "unpriced upgrade" flags on a bundled book (or
// every .fdgbook in a directory) from OPR's live army-book endpoint. Re-imports to a throwaway book and
// copies only costUnpriced onto the existing snapshot by option Id - all other curation (effect sets,
// embedded rules, base retrofits) is preserved. Writes in place. Exit 0 on success, 1 on any failure.
int importBookIdx = Array.IndexOf(args, "--import-book");
if (importBookIdx >= 0 && importBookIdx + 1 < args.Length)
{
    try
    {
        string target = args[importBookIdx + 1];
        string[] bookPaths = Directory.Exists(target)
            ? Directory.EnumerateFiles(target, "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p).ToArray()
            : new[] { target };
        if (bookPaths.Length == 0) { Console.WriteLine($"No {BookFile.EXTENSION_WITH_PERIOD} files in '{target}'."); return; }

        // #378: the official-book index is per game system - fetched lazily so a GDF-only run never
        // touches the AoF endpoint (and vice versa). A book with no GameSystem field is GDF.
        var indexBySystem = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        int totalPriced = 0, missing = 0;
        foreach (string path in bookPaths)
        {
            BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;
            string system = FDG.ArmyBuilding.GameSystems.Normalize(book.GameSystem);
            if (!indexBySystem.TryGetValue(system, out var index))
                indexBySystem[system] = index =
                    FdgRaylib.Import.ArmyForgeBookService.FetchBookIndexAsync(system).GetAwaiter().GetResult();
            // #437: a pre-rename bundled book finds its renamed OPR entry (OprBookNames).
            if (!index.TryGetValue(book.Name, out string? uid)
                && !index.TryGetValue(OprBookNames.Current(book.Name, book.GameSystem), out uid))
            {
                Console.WriteLine($"  {book.Name}: no OPR official {system} book by that name - skipped.");
                missing++;
                continue;
            }
            string raw = FdgRaylib.Import.ArmyForgeBookService.FetchBookJsonAsync(uid, system).GetAwaiter().GetResult();
            var report = FdgRaylib.Import.ArmyForgeBookService.RefreshCosts(book, raw);
            File.WriteAllText(path, JsonSerializer.Serialize(book, RuleJson.Options));
            totalPriced += report.Priced;
            Console.WriteLine($"  {report.BookName}: recovered {report.Priced} previously-unpriced cost(s), "
                + $"repriced {report.Repriced}, {report.Unmatched} option(s) not in the live book.");
            foreach (string s in report.Samples) Console.WriteLine($"      {s}");
        }
        Console.WriteLine($"Done: {bookPaths.Length - missing}/{bookPaths.Length} book(s) refreshed, "
            + $"{totalPriced} option(s) got a recovered price.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Book refresh failed: {ex.Message}");
        Environment.Exit(1);
    }
    return;
}

// --import-section-shapes <book.fdgbook | dir>  (#383): re-stamp the per-model "Any model may ..."
// upgrade sections (Affects=Any + perModelBudget) on a bundled book (or every .fdgbook in a directory)
// from OPR's live army-book endpoint - the classification needs the raw `select`/`model` fields the
// snapshot never stored. Same transfer discipline as --import-book: matched by (unit, section) Id,
// everything else on the snapshot preserved. Writes in place. Exit 0 on success, 1 on any failure.
int shapesIdx = Array.IndexOf(args, "--import-section-shapes");
if (shapesIdx >= 0 && shapesIdx + 1 < args.Length)
{
    try
    {
        string target = args[shapesIdx + 1];
        string[] bookPaths = Directory.Exists(target)
            ? Directory.EnumerateFiles(target, "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p).ToArray()
            : new[] { target };
        if (bookPaths.Length == 0) { Console.WriteLine($"No {BookFile.EXTENSION_WITH_PERIOD} files in '{target}'."); return; }

        // #378: per-system index, lazily fetched - same discipline as --import-book above.
        var indexBySystem = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        int totalStamped = 0, missing = 0;
        foreach (string path in bookPaths)
        {
            BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;
            string system = FDG.ArmyBuilding.GameSystems.Normalize(book.GameSystem);
            if (!indexBySystem.TryGetValue(system, out var index))
                indexBySystem[system] = index =
                    FdgRaylib.Import.ArmyForgeBookService.FetchBookIndexAsync(system).GetAwaiter().GetResult();
            // #437: a pre-rename bundled book finds its renamed OPR entry (OprBookNames).
            if (!index.TryGetValue(book.Name, out string? uid)
                && !index.TryGetValue(OprBookNames.Current(book.Name, book.GameSystem), out uid))
            {
                Console.WriteLine($"  {book.Name}: no OPR official {system} book by that name - skipped.");
                missing++;
                continue;
            }
            string raw = FdgRaylib.Import.ArmyForgeBookService.FetchBookJsonAsync(uid, system).GetAwaiter().GetResult();
            var report = FdgRaylib.Import.ArmyForgeBookService.RefreshPerModelSections(book, raw);
            if (report.Stamped > 0)
                File.WriteAllText(path, JsonSerializer.Serialize(book, RuleJson.Options));
            totalStamped += report.Stamped;
            Console.WriteLine($"  {report.BookName}: stamped {report.Stamped} per-model section(s), "
                + $"{report.Unmatched} section(s) not in the live book.");
            foreach (string s in report.Samples) Console.WriteLine($"      {s}");
        }
        Console.WriteLine($"Done: {bookPaths.Length - missing}/{bookPaths.Length} book(s) checked, "
            + $"{totalStamped} section(s) stamped per-model.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Section-shape refresh failed: {ex.Message}");
        Environment.Exit(1);
    }
    return;
}

// --import-spells <snapshotDir> <book.fdgbook | dir>  (#377): re-stamp ONLY the spells (and their
// synthesized "<Spell> Effect" definitions) on a bundled book (or every .fdgbook in a directory) from
// the off-repo OPR JSON snapshots, matched by book name -> "<Name>.json". Same targeted-stamp
// discipline as --import-section-shapes: the bundled books carry post-bake live-API passes (#219
// prices, #383 shapes) that a full re-import would wipe. Writes in place only when spells changed.
int spellsIdx = Array.IndexOf(args, "--import-spells");
if (spellsIdx >= 0 && spellsIdx + 2 < args.Length)
{
    try
    {
        string snapshotDir = args[spellsIdx + 1];
        string target = args[spellsIdx + 2];
        string[] bookPaths = Directory.Exists(target)
            ? Directory.EnumerateFiles(target, "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p).ToArray()
            : new[] { target };
        if (bookPaths.Length == 0) { Console.WriteLine($"No {BookFile.EXTENSION_WITH_PERIOD} files in '{target}'."); return; }

        int totalStamped = 0, missing = 0;
        foreach (string path in bookPaths)
        {
            string before = File.ReadAllText(path);
            BookFile book = JsonSerializer.Deserialize<BookFile>(before, RuleJson.Options)!;
            string snapshotPath = Path.Combine(snapshotDir, book.Name + ".json");
            // #437: a pre-rename bundled book reads its renamed snapshot (OprBookNames).
            if (!File.Exists(snapshotPath))
                snapshotPath = Path.Combine(snapshotDir, OprBookNames.Current(book.Name, book.GameSystem) + ".json");
            if (!File.Exists(snapshotPath))
            {
                Console.WriteLine($"  {book.Name}: no snapshot '{snapshotPath}' - skipped.");
                missing++;
                continue;
            }
            int stamped = OprBookImporter.RestampSpells(book, File.ReadAllText(snapshotPath),
                msg => Console.WriteLine($"  {msg}"));
            string after = JsonSerializer.Serialize(book, RuleJson.Options);
            if (after != before) File.WriteAllText(path, after);
            totalStamped += stamped;
            Console.WriteLine($"  {book.Name}: {stamped} spell(s) stamped" +
                (after == before ? " (unchanged)" : ""));
        }
        Console.WriteLine($"Done: {bookPaths.Length - missing}/{bookPaths.Length} book(s) stamped, " +
            $"{totalStamped} spell(s).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Spell re-stamp failed: {ex.Message}");
        Environment.Exit(1);
    }
    return;
}

// --apply-rules <book.fdgbook> <supplement.json ...>  (#153): merge curated rule definitions into an
// existing book snapshot in place — the definitions the book references (plus what those grant) embed
// into the book's ruleDefinitions, replace-by-name, so re-applying after editing the supplement is
// idempotent. Multiple supplement files merge later-wins by name before the bake (#375: AoF books bake
// against GDF + AoF, so an AoF redefinition of a shared name wins; GDF books keep GDF alone).
// Validation is hard-fail; an invalid supplement leaves the book untouched.
int applyIdx = Array.IndexOf(args, "--apply-rules");
if (applyIdx >= 0 && applyIdx + 2 < args.Length)
{
    string bookPath = args[applyIdx + 1];
    BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(bookPath), RuleJson.Options)!;
    var supplement = RuleSupplementSet.LoadMerged(TrailingPaths(args, applyIdx + 2));
    var embedded = BookRuleSupplement.Apply(book, supplement, msg => Console.WriteLine($"  {msg}"));
    File.WriteAllText(bookPath, JsonSerializer.Serialize(book, RuleJson.Options));
    Console.WriteLine($"'{book.Name}': embedded {embedded.Count} rule definitions " +
        $"({string.Join(", ", embedded)}) -> {bookPath}");
    return;
}

// --validate-rules <supplement.json ...>  (#153): authoring aid — strict-parse the supplement(s) and
// validate every definition (hook/capability fit, granted names resolve, no duplicates) without touching
// a book. Multiple files validate as one later-wins merged universe (#375), so an AoF definition may
// grant a GDF-supplement name; validate a file alone to check it is self-contained.
int validateIdx = Array.IndexOf(args, "--validate-rules");
if (validateIdx >= 0 && validateIdx + 1 < args.Length)
{
    var supplement = RuleSupplementSet.LoadMerged(TrailingPaths(args, validateIdx + 1));
    var problems = BookRuleSupplement.ValidateAll(supplement);
    foreach (string problem in problems)
        Console.WriteLine($"  {problem}");
    Console.WriteLine(problems.Count == 0
        ? $"OK: {supplement.Count} definitions, no problems."
        : $"{problems.Count} problem(s) in {supplement.Count} definitions.");
    return;
}

// --rule-coverage <booksDir>  (#196 slice 1 / SYS-5): the import reconciliation report the audit asked
// for. Mirrors what army load actually does — CoreRuleCatalog + each book's own embedded rule
// definitions, walked over every reference at its real attachment scope (unit rules/items, weapon
// profiles, and the same three inside every upgrade option) — so a name with no definition anywhere and
// a name whose definition disagrees with its attachment scope are reported separately, and a name that
// resolves cleanly (including a weapon-scoped rule reached via a unit-level wargear bundle, which #197
// slice 0 made a legal attach, not a mismatch) is not reported at all.
int coverageIdx = Array.IndexOf(args, "--rule-coverage");
if (coverageIdx >= 0 && coverageIdx + 1 < args.Length)
{
    RuleCoverageReport.Run(args[coverageIdx + 1]);
    return;
}

// --dead-upgrades <booksDir> [--stripped]  (#461): every Replace section no loadout of its unit can satisfy
// (a pick there compiles to nothing at 0 pts), found by compiling candidate loadouts with ListCompiler itself -
// a string compare of target names over-reports by the hundred (plurals, "2x" prefixes, item bundles).
// --stripped also lists the legal-but-conflicting pairs (one pick leaves another nothing to replace), which
// the list validator warns about at build time.
int deadIdx = Array.IndexOf(args, "--dead-upgrades");
if (deadIdx >= 0 && deadIdx + 1 < args.Length)
{
    bool listStripped = args.Contains("--stripped");
    int books = 0, dead = 0, stripped = 0;
    foreach (string path in Directory.EnumerateFiles(args[deadIdx + 1], "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p))
    {
        BookFile? book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options);
        if (book is null) continue;
        books++;
        foreach (DeadReplaceSection d in DeadUpgradePicks.NeverApplicable(book))
        {
            Console.WriteLine($"DEAD      {d}");
            dead++;
        }
        IReadOnlyList<StrippedReplaceSection> pairs = DeadUpgradePicks.StrippedByAnotherPick(book);
        stripped += pairs.Count;
        if (listStripped)
            foreach (StrippedReplaceSection s in pairs) Console.WriteLine($"STRIPPED  {s}");
    }
    Console.WriteLine($"{books} books: Dead {dead}, stripped-by-another-pick pairs {stripped}" +
        (listStripped ? "." : " (--stripped lists them)."));
    return;
}

// --book-to-army <book.fdgbook> <out.fdgarmy>  (#153): dev/verify — compile every unit of a book at base size,
// proving the whole book compiles; writes a small (first-few-units) playable army for a headless smoke.
int b2aIdx = Array.IndexOf(args, "--book-to-army");
if (b2aIdx >= 0 && b2aIdx + 2 < args.Length)
{
    BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(args[b2aIdx + 1]), RuleJson.Options)!;

    BuilderList Base(IEnumerable<FDG.SaveLoad.UnitFileEntry>? _ = null, int take = int.MaxValue)
    {
        var list = new BuilderList { Name = book.Name, BookName = book.Name, PointsLimit = 100000 };
        foreach (RosterUnit u in book.Units.Take(take))
            list.Units.Add(new BuilderUnit { RosterUnitId = u.Id, ModelCount = u.BaseModelCount });
        return list;
    }

    BuiltArmyFile all = ListCompiler.Compile(book, Base());               // proves every unit compiles
    BuiltArmyFile small = ListCompiler.Compile(book, Base(take: 4));      // small, playable for a smoke
    File.WriteAllText(args[b2aIdx + 2], JsonSerializer.Serialize(small, RuleJson.Options));
    Console.WriteLine($"'{book.Name}': all {all.Units.Count} units compiled ({all.TotalPoints} pts); wrote {small.Units.Count}-unit army -> {args[b2aIdx + 2]}");
    return;
}

// --retrofit-editable <fileOrDir> [more...]  (#357): make already-saved armies re-editable in the Forge.
// A plain .fdgarmy stores the RESULT of its upgrade picks, never the picks, so the Forge cannot reopen it
// (#307). This solves the picks back out against the bundled book (SelectionSolver) and attaches them as an
// editable session, leaving the playable half byte-for-byte alone. Idempotent - a file that already carries
// a session is skipped. Writes in place ONLY when every unit solved exactly; add --dry-run to report first.
int editableIdx = Array.IndexOf(args, "--retrofit-editable");
if (editableIdx >= 0 && editableIdx + 1 < args.Length)
{
    bool dryRun = args.Contains("--dry-run");
    List<string> targets = args.Skip(editableIdx + 1).TakeWhile(a => !a.StartsWith("--"))
        .SelectMany(t => Directory.Exists(t)
            ? Directory.GetFiles(t, "*" + ArmyListFile.EXTENSION_WITH_PERIOD, SearchOption.AllDirectories)
                .OrderBy(p => p).ToArray()
            : new[] { t })
        .ToList();

    var books = new List<BookFile>();
    string booksDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Books");
    if (Directory.Exists(booksDir))
        foreach (string p in Directory.EnumerateFiles(booksDir, "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p))
            try
            {
                BookFile? b = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(p), RuleJson.Options);
                if (b is not null) books.Add(b);
            }
            catch { /* a malformed book just means one fewer faction can be matched */ }

    int converted = 0, alreadyEditable = 0, failed = 0;
    foreach (string path in targets)
    {
        string name = Path.GetFileName(path);
        BuiltArmyFile? army;
        try { army = JsonSerializer.Deserialize<BuiltArmyFile>(File.ReadAllText(path), RuleJson.Options); }
        catch (Exception ex) { Console.WriteLine($"  UNREADABLE {name}: {ex.Message}"); failed++; continue; }

        if (army is null) { Console.WriteLine($"  UNREADABLE {name}: not an army list."); failed++; continue; }
        if (army.Selections is not null && army.Book is not null)
        {
            Console.WriteLine($"  already editable: {name}");
            alreadyEditable++;
            continue;
        }

        // #378: the faction-name match is gated on the army's game system (absent = GDF), because four
        // AoF faction names collide with GDF books and the wrong book solves to the wrong upgrades.
        // #437: and it holds across OPR's book renames (OprBookNames).
        BookFile? book = books.FirstOrDefault(b => OprBookNames.Matches(b, army.Faction, army.GameSystem));
        if (book is null)
        {
            Console.WriteLine($"  NO BOOK    {name}: no bundled book matches faction '{army.Faction}'.");
            failed++;
            continue;
        }

        ArmySolve solve = SelectionSolver.Solve(book, army);
        if (!solve.Complete)
        {
            Console.WriteLine($"  UNSOLVED   {name}: {solve.SolvedCount}/{solve.Units.Count} units solved.");
            foreach (UnitSolve u in solve.Units.Where(u => !u.Solved))
                Console.WriteLine($"               - {u.UnitName}: {u.Failure}");
            failed++;
            continue;
        }

        BuiltArmyFile attached = EditableSession.Attach(army, solve.Selections!, book);

        // Hard guard: this tool ADDS an editable session, it never re-prices or re-shapes the army. Compare
        // the playable projection (the base-type view, which is all the engine ever reads) before and after,
        // and refuse to write if a single byte moved.
        string before = JsonSerializer.Serialize<ArmyListFile>(army, RuleJson.Options);
        string after = JsonSerializer.Serialize<ArmyListFile>(attached, RuleJson.Options);
        if (before != after)
        {
            Console.WriteLine($"  REFUSED    {name}: the playable half would change - not written.");
            failed++;
            continue;
        }

        if (!dryRun) File.WriteAllText(path, JsonSerializer.Serialize(attached, attached.GetType(), RuleJson.Options));
        Console.WriteLine($"  {(dryRun ? "would convert" : "converted")}: {name} ({solve.Units.Count} units)");

        // What reopening it in the Forge would change (#356 shows the same figures in its modal). Nonzero is
        // expected on an OPR import - their points are theirs - but the user should see it before playing.
        EditableSessionDrift? drift = EditableSession.Measure(attached);
        if (drift is { Differs: true })
            Console.WriteLine($"               reopening rebuilds it as {drift.RebuiltPoints} pts "
                + $"(saved: {drift.SavedPoints}), {drift.RebuiltUnitCount} units (saved: {drift.SavedUnitCount})"
                + (drift.DroppedUnits.Count > 0 ? $", dropping {string.Join(", ", drift.DroppedUnits)}" : ""));
        converted++;
    }

    Console.WriteLine($"Retrofit complete: {converted} converted, {alreadyEditable} already editable, " +
        $"{failed} left alone (of {targets.Count}).{(dryRun ? " [dry run - nothing written]" : "")}");
    return;
}

// --reforge <fileOrDir> [more...] [--dry-run]  (#440): rebuild saved Forge armies against the CURRENT bundled
// books (ArmyReforge): recover each unit's picks (SelectionSolver, then label translation of the file's own
// selections), recompile, and write the result in place - stats, rules, spells, effect sets and points all the
// bundled edition's, and the file reopens in the Forge. A file on the same ruleset as the bundled book (same
// major.minor, #482 D7: a 3.6.0 list against the 3.6.1 book) is recompiled from its own selections by id, only a
// unit whose picks no longer re-apply is repaired / recovered, and no bracket fit runs - a list the patch moved
// out of its bracket is reported "OUT OF BRACKET", not re-fitted. Prints a per-army report; units nothing could
// recover are listed as UNSOLVED and left out of the written file. --dry-run reports without writing. Pass FILES,
// not a folder, when the folder holds lists you do not want rewritten (a folder argument takes every .fdgarmy).
int reforgeIdx = Array.IndexOf(args, "--reforge");
if (reforgeIdx >= 0 && reforgeIdx + 1 < args.Length)
{
    bool dryRun = args.Contains("--dry-run");
    List<string> targets = args.Skip(reforgeIdx + 1).TakeWhile(a => !a.StartsWith("--"))
        .SelectMany(t => Directory.Exists(t)
            ? Directory.GetFiles(t, "*" + ArmyListFile.EXTENSION_WITH_PERIOD, SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.Ordinal).ToArray()
            : new[] { t })
        .ToList();

    var books = new List<BookFile>();
    string booksDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Books");
    foreach (string p in Directory.EnumerateFiles(booksDir, "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p, StringComparer.Ordinal))
        books.Add(JsonSerializer.Deserialize<BookFile>(File.ReadAllText(p), RuleJson.Options)!);

    // Each file is independent and the search is CPU-bound, so files run in parallel; the reports print in
    // file order once all are in. Every worker reads its own copy of the books (the compiler never mutates them,
    // but a shared mutable list is not worth trusting across threads for a dev tool).
    var reports = new ArmyReforge.Report?[targets.Count];
    var unreadable = new string?[targets.Count];
    Parallel.For(0, targets.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
    {
        try
        {
            BuiltArmyFile? army = JsonSerializer.Deserialize<BuiltArmyFile>(File.ReadAllText(targets[i]), RuleJson.Options);
            if (army is null) { unreadable[i] = "not an army list"; return; }
            List<BookFile> ownBooks = books.Select(b =>
                JsonSerializer.Deserialize<BookFile>(JsonSerializer.Serialize(b, RuleJson.Options), RuleJson.Options)!).ToList();
            reports[i] = ArmyReforge.Reforge(Path.GetFileName(targets[i]), army, ownBooks);
        }
        catch (Exception ex) { unreadable[i] = ex.Message; }
    });

    int written = 0, incomplete = 0, failed = 0;
    for (int i = 0; i < targets.Count; i++)
    {
        string path = targets[i];
        if (reports[i] is not { } report)
        {
            Console.WriteLine($"== {Path.GetFileName(path)}\n   UNREADABLE: {unreadable[i]}");
            failed++;
            continue;
        }
        foreach (string line in ArmyReforge.Format(report)) Console.WriteLine(line);
        if (report.Rebuilt is null) { failed++; continue; }
        if (report.Unsolved > 0) incomplete++;
        if (!dryRun)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(report.Rebuilt, report.Rebuilt.GetType(), RuleJson.Options));
            written++;
        }
    }
    Console.WriteLine($"Reforge complete: {(dryRun ? "[dry run - nothing written]" : $"{written} written")}, "
        + $"{incomplete} with unsolved units, {failed} failed (of {targets.Count}).");
    return;
}

// --build-list <spec.json> [more...] [--dry-run]: compile hand-written list specs against the bundled books
// (ArmyListSpec) and write each .fdgarmy the Army Forge would save. A spec with an Error is reported and not written.
int buildListIdx = Array.IndexOf(args, "--build-list");
if (buildListIdx >= 0 && buildListIdx + 1 < args.Length)
{
    bool dryRun = args.Contains("--dry-run");
    string booksDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Books");
    int written = 0, refused = 0;
    foreach (string specPath in args.Skip(buildListIdx + 1).TakeWhile(a => !a.StartsWith("--")))
    {
        ArmyListSpec.Result built;
        try { built = ArmyListSpec.Build(ArmyListSpec.Read(specPath), booksDir); }
        catch (Exception ex) { Console.WriteLine($"== {specPath}\n   UNREADABLE: {ex.Message}"); refused++; continue; }
        if (built.Lines.Count == 0) Console.WriteLine($"== {specPath}");
        foreach (string line in built.Lines) Console.WriteLine(line);
        foreach (string error in built.Errors) Console.WriteLine($"   ERROR: {error}");
        foreach (string warning in built.Warnings) Console.WriteLine($"   warning: {warning}");
        if (built.Army is null || built.Errors.Count > 0) { refused++; continue; }
        if (!dryRun)
        {
            File.WriteAllText(built.OutPath, JsonSerializer.Serialize(built.Army, built.Army.GetType(), RuleJson.Options));
            written++;
        }
    }
    Console.WriteLine($"Build complete: {(dryRun ? "[dry run - nothing written]" : $"{written} written")}, {refused} refused.");
    return;
}

// --retrofit-effects <fileOrDir> [more...]  (#239): stamp weapon effect-set keys into existing data.
// Books get their faction's default sets; armies get army-level defaults plus per-weapon keyword keys
// (explicit keys already in a file are never touched). Idempotent — re-run after a keyword-table change.
int retrofitIdx = Array.IndexOf(args, "--retrofit-effects");
if (retrofitIdx >= 0 && retrofitIdx + 1 < args.Length)
{
    List<string> retrofitTargets = args.Skip(retrofitIdx + 1).TakeWhile(a => !a.StartsWith("--"))
        .SelectMany(t => Directory.Exists(t)
            ? Directory.GetFiles(t, "*" + BookFile.EXTENSION_WITH_PERIOD, SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(t, "*" + ArmyListFile.EXTENSION_WITH_PERIOD, SearchOption.AllDirectories))
            : new[] { t })
        .ToList();
    int retrofitPatched = 0;
    foreach (string path in retrofitTargets)
    {
        bool changed;
        if (path.EndsWith(BookFile.EXTENSION_WITH_PERIOD, StringComparison.OrdinalIgnoreCase))
        {
            BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;
            changed = WeaponEffectAssigner.ApplyToBook(book);
            if (changed) File.WriteAllText(path, JsonSerializer.Serialize(book, RuleJson.Options));
        }
        else
        {
            // Deserialize as BuiltArmyFile so a forge army's selections/book snapshot survives the
            // round-trip (#236); a hand-authored army has both null and re-saves as the base type.
            BuiltArmyFile army = JsonSerializer.Deserialize<BuiltArmyFile>(File.ReadAllText(path), RuleJson.Options)!;
            changed = WeaponEffectAssigner.ApplyToArmy(army);
            if (changed)
                File.WriteAllText(path, army.Book != null
                    ? JsonSerializer.Serialize(army, RuleJson.Options)
                    : JsonSerializer.Serialize<ArmyListFile>(army, RuleJson.Options));
        }
        Console.WriteLine($"  {(changed ? "patched" : "unchanged")}: {path}");
        if (changed) retrofitPatched++;
    }
    Console.WriteLine($"Retrofit complete: {retrofitPatched}/{retrofitTargets.Count} file(s) patched.");
    return;
}

// --retrofit-bases <fileOrDir> [more...]  (#225): correct rectangular base orientation in existing data.
// OPR writes its base spec length-first and the engine runs HeightInches along the facing, so books
// imported before the fix have the two swapped (a 60x35 bike faced across its 35mm axis). Idempotent —
// only entries with Width > Height are touched, and a corrected base never matches again.
int retrofitBasesIdx = Array.IndexOf(args, "--retrofit-bases");
if (retrofitBasesIdx >= 0 && retrofitBasesIdx + 1 < args.Length)
{
    List<string> targets = args.Skip(retrofitBasesIdx + 1).TakeWhile(a => !a.StartsWith("--"))
        .SelectMany(t => Directory.Exists(t)
            ? Directory.GetFiles(t, "*" + BookFile.EXTENSION_WITH_PERIOD, SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(t, "*" + ArmyListFile.EXTENSION_WITH_PERIOD, SearchOption.AllDirectories))
            : new[] { t })
        .ToList();
    int patched = 0;
    int estimated = 0;
    bool verbose = args.Contains("--verbose");
    foreach (string path in targets)
    {
        bool changed;
        var estimates = new List<string>();
        if (path.EndsWith(BookFile.EXTENSION_WITH_PERIOD, StringComparison.OrdinalIgnoreCase))
        {
            BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;
            changed = BaseOrientationRetrofit.ApplyToBook(book, estimates);
            if (changed) File.WriteAllText(path, JsonSerializer.Serialize(book, RuleJson.Options));
        }
        else
        {
            // As #239: read as BuiltArmyFile so a forge army's selections/book snapshot survive the
            // round-trip (#236), and re-serialize as the base type when there is no forge block.
            BuiltArmyFile army = JsonSerializer.Deserialize<BuiltArmyFile>(File.ReadAllText(path), RuleJson.Options)!;
            changed = BaseOrientationRetrofit.ApplyToArmy(army, estimates);
            if (changed)
                File.WriteAllText(path, army.Book != null
                    ? JsonSerializer.Serialize(army, RuleJson.Options)
                    : JsonSerializer.Serialize<ArmyListFile>(army, RuleJson.Options));
        }
        Console.WriteLine($"  {(changed ? "patched" : "unchanged")}: {path}"
            + (estimates.Count > 0 ? $"  ({estimates.Count} base(s) estimated)" : string.Empty));
        // #225 defect B: an estimated base is invented, not imported. Never let that pass silently -
        // --verbose names every one so the guesses can be reviewed.
        if (verbose)
            foreach (string e in estimates) Console.WriteLine($"      estimated: {e}");
        estimated += estimates.Count;
        if (changed) patched++;
    }
    Console.WriteLine($"Base retrofit complete: {patched}/{targets.Count} file(s) patched, "
        + $"{estimated} base(s) estimated from unit rules (pass --verbose to list them).");
    return;
}

// --replay <file.fdgreplay> --dump | --events | --stats | --verify | --export OUT | --at STEP --make-save OUT
// (#455): read a recorded game headless - the step timeline, every event, sizes, an integrity check, the raw
// JSONL, or a resumable save cut at a step (for --scenario). Exit 0 on success, 1 with a one-line reason.
if (args.Contains("--replay"))
{
    Environment.Exit(ReplayTool.Run(args, Console.Out));
}

// --make-scenario <scenario.json> <out.fdgsave>  (#167 T1): compile a compact scenario JSON (armies,
// placements, wounds/tokens, whose activation it is) into a resumable save positioned at the start of
// the active player's activation. Author a rule test in ~20 lines of JSON instead of playing to it.
int makeScenarioIdx = Array.IndexOf(args, "--make-scenario");
if (makeScenarioIdx >= 0 && makeScenarioIdx + 2 < args.Length)
{
    string outPath = args[makeScenarioIdx + 2];
    try
    {
        string saveJson = ScenarioCompiler.CompileFileToSaveJson(args[makeScenarioIdx + 1]);
        string? outDir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
        File.WriteAllText(outPath, saveJson);
        Console.WriteLine($"Compiled scenario '{args[makeScenarioIdx + 1]}' -> {outPath}");
    }
    catch (ScenarioCompileException ex)
    {
        Console.WriteLine($"Scenario error: {ex.Message}");
        Environment.Exit(1);
    }
    return;
}

// --scenario <file.json|file.fdgsave>  (#167): launch straight into a scenario, skipping the main menu
// AND the lobby — slot 0 is the local player, every other slot is AI. A .json compiles in-memory first;
// a .fdgsave (from --make-scenario or an in-game save) loads directly. Works headless and in the GUI.
int scenarioIdx = Array.IndexOf(args, "--scenario");
string? scenarioPath = scenarioIdx >= 0 && scenarioIdx + 1 < args.Length ? args[scenarioIdx + 1] : null;

// --all-ai: scenario slot 0 is AI too (bot-vs-bot observation, GUI or headless).
// --log-decisions: interleave each planning AI's candidate-table narration into stdout (FdgLab's
// flag on the scenario path; the AI resolvers have no other sink in an ordinary game - #264 note).
bool scenarioAllAi = args.Contains("--all-ai");
bool scenarioLogDecisions = args.Contains("--log-decisions");

// --army <path> (#153): non-interactive headless smoke — both players load <path>, then EOF defaults take
// over (exactly what the old `printf "1\n<path>\n..." |` pipe idiom did, minus the pipe).
int armyIdx = Array.IndexOf(args, "--army");
if (headless && armyIdx >= 0 && armyIdx + 1 < args.Length)
{
    string armyPath = args[armyIdx + 1];
    Console.SetIn(new StringReader($"1\n{armyPath}\n1\n{armyPath}\n"));
}

// #412: anonymous usage analytics. Headless and --scenario runs (automation, the developer's own
// testing) never send, nor do -dev builds; FDG_ANALYTICS=1 overrides that for testing the pipeline.
// Nothing is sent from any run until the player has clicked through the first-launch notice.
UsageAnalytics.Initialize(
    headless ? "headless" : scenarioPath != null ? "scenario" : null);

var app = new CliApp(headless, slowDelayMs, diceSeed, aiProfile, recordReplay);

if (headless)
{
    currentReplay = () => app.Replay; // #452

    if (scenarioPath != null)
    {
        try
        {
            var (scenarioStore, priorReplay) = ScenarioLauncher.LoadStoreWithReplay(scenarioPath, out _);
            await app.RunScenarioAsync(scenarioStore, scenarioAllAi, scenarioLogDecisions, priorReplay);
        }
        catch (ScenarioCompileException ex)
        {
            Console.WriteLine($"Scenario error: {ex.Message}");
            Environment.Exit(1);
        }
        WriteReplayIfAny();
        return;
    }

    app.Prepare();
    await app.RunAsync();
    WriteReplayIfAny();
    UsageAnalytics.Shutdown();
}
else
{
    var renderer = new RaylibRenderer();

    // ── Main Menu ──────────────────────────────────────────────────────────────
    // #412: menu clicks record nothing (Chris, 2026-10-28) - the one screen-usage event is the Combat
    // Calculator kept open for a minute, below.
    renderer.MainMenu.OnHostClicked = () =>
        renderer.NavigateTo(renderer.HostModal);

    renderer.MainMenu.OnArmyBuilderClicked = () =>
        renderer.NavigateTo(renderer.ArmyBuilder);

    renderer.MainMenu.OnArmyForgeClicked = () =>
        renderer.NavigateTo(renderer.ArmyForge);

    // #412: "used the calculator" = still open a minute after opening it; a quick peek records nothing.
    var calculatorDwell = new DwellTimer(TimeSpan.FromMinutes(1),
        () => UsageAnalytics.FeatureOpened(AnalyticsFeatures.CombatCalculator));
    renderer.MainMenu.OnCombatCalculatorClicked = () =>
    {
        calculatorDwell.Entered();
        renderer.NavigateTo(renderer.CombatCalculator);
    };

    renderer.MainMenu.OnClientClicked = () =>
        renderer.NavigateTo(renderer.ClientModal);

    // The public-listing heartbeat (#271), when the host ticked "List publicly". Stopped on every
    // lobby/game exit path below; a missed path only means the entry lingers until the registry's
    // 90s TTL, so this is belt-and-braces rather than load-bearing.
    PublicListingService? activeListing = null;
    NatPortMapper? activeMapper = null;
    // The live lobby view model, host or client (#279). Unlike the listing, tearing this down IS
    // load-bearing: disposing it stops the host's listener (releasing the port for the next lobby)
    // or closes the client's connection (freeing its roster slot on the host). Before this, an
    // abandoned host lobby kept serving the port as a zombie while the next lobby's listener
    // silently failed to bind - joins and chat went to a lobby no UI was bound to.
    ILobbyViewModel? activeLobby = null;
    // #452: the no-lobby --scenario game's recording (below); otherwise the replay is the lobby's.
    IReplaySource? scenarioReplay = null;
    currentReplay = () => activeLobby?.Replay ?? scenarioReplay;
    void TeardownLobby()
    {
        StopListing();
        activeLobby?.Dispose();
        activeLobby = null;
    }
    // `blocking` is for app exit only: it waits for the router to confirm the UPnP removal, which there
    // is no later moment to do. Every in-session call leaves it false - waiting on a slow router there
    // froze the UI for most of a second on the way back to the main menu.
    void StopListing(bool blocking = false)
    {
        activeListing?.Dispose();
        activeListing = null;
        // Removes the UPnP port mapping too (#271), so we don't leave a router port open past the
        // session. Best-effort; a missed path just leaves the mapping to the router's lease TTL.
        if (blocking) activeMapper?.DisposeBlocking();
        else activeMapper?.Dispose();
        activeMapper = null;
    }

    // ── Load Game (work item #052): open a .fdgsave, resume it as host ───────────
    // Shared by the main menu's Load Game and the in-game menu's Load (#246); the latter tears the
    // current game down and returns to the menu before calling this.
    void LoadGameFlow()
    {
        var saveFilter = new FileFilter(
            $"Saved Game (*{GameSaveFile.EXTENSION_WITH_PERIOD})",
            new[] { $"*{GameSaveFile.EXTENSION_WITH_PERIOD}" });

        var (canceled, paths) = TinyDialogs.OpenFileDialog("Load Game", "", false, saveFilter);
        if (canceled) return;

        string path = paths?.FirstOrDefault() ?? "";
        if (!File.Exists(path)) return;

        GameDataStore loadedStore;
        byte[]? priorReplay; // #453: the save's replay, which the resumed game's recording continues
        string? saveRulesVersion;
        try
        {
            (loadedStore, priorReplay) = GameSaveSerializer.LoadWithReplay(File.ReadAllText(path), out saveRulesVersion);
        }
        catch (Exception ex)
        {
            WriteCrash("Load game failed", ex);
            return;
        }

        // Release any previous lobby's listener/connection first (#279), so this host can bind.
        TeardownLobby();

        FDGHost host = new FDGHost();
        Task hostTask = host.StartAsync();

        // Same silent-bind-failure guard as HostModal.CreateServer (#279): a port conflict faults the
        // task before its first await, and discarding it would open a lobby around a dead server.
        if (hostTask.IsFaulted)
        {
            Console.WriteLine($"Host failed to start: {hostTask.Exception?.GetBaseException().Message}");
            return;
        }

        // #444 D2: the save's rules stamp rides into the lobby, which shows the amber legacy-save line for a
        // pre-3.6 save (no stamp) or one from another ruleset. Echoed to the console like the CLI does.
        if (LegacySaveNotice.Line(saveRulesVersion) is string saveNotice) Console.WriteLine(saveNotice);

        // #310: the saved player name, same as a fresh host lobby uses.
        var lobby = new LobbyViewModel_Host(UserConfig.Current.PlayerName, "Loaded Game", "", host, loadedStore,
            saveRulesVersion, priorReplay);
        activeLobby = lobby;
        renderer.LobbyScreen.SetViewModel(lobby);
        renderer.NavigateTo(renderer.LobbyScreen);
    }

    renderer.MainMenu.OnLoadGameClicked = LoadGameFlow;
    renderer.OnLoadGameRequested        = LoadGameFlow;

    renderer.MainMenu.OnQuitClicked = renderer.RequestClose;

    // ── Army Builder ───────────────────────────────────────────────────────────
    renderer.ArmyBuilder.OnBack = () =>
        renderer.NavigateTo(renderer.MainMenu);

    // ── Army Forge (#153) ────────────────────────────────────────────────────────
    renderer.ArmyForge.OnBack = () =>
        renderer.NavigateTo(renderer.MainMenu);

    // ── Combat Calculator (#397) ─────────────────────────────────────────────────
    renderer.CombatCalculator.OnBack = () =>
    {
        calculatorDwell.Left();
        renderer.NavigateTo(renderer.MainMenu);
    };

    // ── Replays (#456): browser -> viewer -> back to the browser ──────────────────
    renderer.MainMenu.OnReplaysClicked = () => renderer.NavigateTo(renderer.ReplayBrowser);
    renderer.ReplayBrowser.OnBack = () => renderer.NavigateTo(renderer.MainMenu);
    renderer.ReplayBrowser.OnOpened = session => renderer.ShowReplay(
        new ReplayScreen(session, onExited: () => renderer.NavigateTo(renderer.ReplayBrowser)));

    // ── Host Modal ─────────────────────────────────────────────────────────────
    renderer.HostModal.OnCancel = () =>
        renderer.NavigateTo(renderer.MainMenu);

    renderer.HostModal.OnCreated = (lobby, listing, mapper) =>
    {
        TeardownLobby();
        activeLobby = lobby;
        activeListing = listing;
        activeMapper = mapper;
        renderer.LobbyScreen.SetViewModel(lobby);
        renderer.LobbyScreen.ListedPublicly = listing != null; // #412, after SetViewModel resets it
        renderer.NavigateTo(renderer.LobbyScreen);
    };

    // ── Client Modal ───────────────────────────────────────────────────────────
    renderer.ClientModal.OnCancel = () =>
        renderer.NavigateTo(renderer.MainMenu);

    renderer.ClientModal.OnConnected = lobby =>
    {
        TeardownLobby();
        activeLobby = lobby;
        renderer.LobbyScreen.SetViewModel(lobby);
        renderer.NavigateTo(renderer.LobbyScreen);
    };

    // ── Lobby ──────────────────────────────────────────────────────────────────
    renderer.LobbyScreen.OnBack = () =>
    {
        // Backing out must actually shut the networking down (#279): stop the host's listener /
        // close the client's connection, not just the listing heartbeat.
        TeardownLobby();
        renderer.NavigateTo(renderer.MainMenu);
    };

    // Covers game-over, escape-menu quit-to-menu, and escape-menu load (#271, #279). Not Quit to Desktop or
    // the window's close button: those leave renderer.Run(), and the finally block at the bottom covers them.
    renderer.OnGameExited = () =>
    {
        // #412: leaving a game that hadn't finished is an abandon (suppressed after a game_end).
        GameAnalyticsSession.Current?.Abandoned("menu");
        // #452: a game left through the menu still leaves its replay (a no-op when game over already wrote it
        // and nothing happened since). Before the teardown, which drops the lobby that holds the recording.
        WriteReplayIfAny();
        scenarioReplay = null;
        TeardownLobby();
    };

    // #452: the game is over (host or client, finished or ended by a disconnect): write its replay and say where
    // on the game-over card. Runs on the engine thread before ShowGameOver, after any recovery-save note.
    void WriteReplayForGameOver()
    {
        string? path = WriteReplayIfAny();
        if (path != null)
            renderer.AddGameOverNote($"Replay saved to:\n{path}");
        else if (currentReplay()?.Summary.Steps > 0)
            renderer.AddGameOverNote("Could not save the replay (see the console for why).");
    }

    renderer.LobbyScreen.OnGameLaunched = (tableState, colorFunc, log, overlay, taskDisplay, presentationPlayer, saveGame, chatUI) =>
        renderer.TransitionToGame(tableState, colorFunc, log, overlay, taskDisplay, presentationPlayer, saveGame, chatUI);

    renderer.LobbyScreen.OnGameEnded = result =>
    {
        WriteReplayForGameOver();
        renderer.ShowGameOver(result);
    };

    // #187: a game the engine ended because a player's connection dropped is not lost - the host writes a
    // recovery save automatically (over the internet a brief drop is common, and nobody should have to
    // have thought to save first). This runs on the engine thread, synchronously, before the game-over
    // card is shown: the state machine has unwound but nothing has torn the game down yet, so it is the
    // cleanest snapshot of the game there is. Host only - a client's SaveGameToJson returns null (#054).
    renderer.LobbyScreen.OnGameCompleted = result =>
    {
        if (result.Outcome != EGameOutcome.Disconnect) return;

        string? path = RecoverySave.TryWrite(activeLobby?.SaveGameToJson(), DateTime.UtcNow);
        renderer.SetGameOverNote(path != null
            ? $"Recovery save written to:\n{path}\nLoad Game from the main menu to resume it."
            : "Could not write a recovery save (see the console for why).");
    };

    // ── Local play (Host with no network players) also still works via CliApp ─
    // The old "Host" path now goes through the lobby. CliApp is only used
    // in headless mode above.

    // ── --scenario (#167): straight into the game, no menu, no lobby ──────────
    // Load/compile eagerly so a bad scenario fails fast with a message and no window. The game
    // wiring is deferred to OnWindowReady (first thing inside Run(), window + ImGui live):
    // TransitionToGame attaches the tactical overlay, which creates GL resources (#162) and
    // segfaults before InitWindow. Slot 0 = local player, other slots AI; the engine waits on
    // the resolver registry (assigned in GameGuiWiring.Launch) before requesting decisions.
    if (scenarioPath != null)
    {
        // Headless-only for now: the GUI wiring assigns its interfaces onto the human game, which
        // owns no player under --all-ai (spectator rendering is its own slice if ever wanted).
        if (scenarioAllAi)
        {
            Console.Error.WriteLine("--all-ai requires --headless (the GUI needs a local player on slot 0).");
            Environment.Exit(2);
        }
        try
        {
            // #444 D2: LoadStore prints the legacy-save line to the console; the GUI also gets it in the
            // game log, posted once the log exists (below, beside the #168 rule-drop summary).
            var (scenarioStore, scenarioPriorReplay) = ScenarioLauncher.LoadStoreWithReplay(scenarioPath, out string? legacySaveNotice);
            var parts = ScenarioLauncher.BuildResume(scenarioStore, diceSeed, aiProfile,
                scenarioAllAi,
                scenarioLogDecisions ? slot => line => Console.WriteLine($"[ai {slot}] {line}") : null);

            var players = new List<(PlayerID ID, string Name)>();
            for (int i = 0; i < parts.SavedInfos.Count; i++)
                players.Add((parts.SavedInfos[i].PlayerID,
                    i == 0 && !scenarioAllAi ? "Player 1" : $"Player {i + 1} (AI)"));

            // #201: a compiled scenario carries its GameSettings in the store's progress record;
            // absent (or a pre-#201 save) means the default ON.
            GameSettings scenarioSettings = GameProgressUtilities.TryGetProgress(parts.Store)?.Settings
                ?? GameSettings.GetDefault();

            FDGServer? scenarioServer = null; // built after Launch below; saves go through it (#453)
            renderer.OnWindowReady = () =>
            {
                GameGuiWiring.Launch(parts.HumanGame, players,
                    saveGameToJson: () => scenarioServer?.SaveGame() ?? GameSaveSerializer.Save(parts.Store),
                    onLaunched: renderer.TransitionToGame,
                    coverProximityExceptions: scenarioSettings.CoverProximityExceptionsEnabled,
                    tableBackground: scenarioSettings.TableBackground,
                    seeThroughFriendlyUnits: scenarioSettings.SeeThroughFriendlyUnits);

                var scenarioRecorder = ReplayRecorder.Continue(scenarioPriorReplay); // #450; #453 continues a save's
                parts.HumanGame.AttachReplay(scenarioRecorder);
                scenarioReplay = scenarioRecorder; // #452
                scenarioServer = new FDGServer(parts.Store, parts.Bus, parts.Slots,
                    new RealtimePresentationClock(), replay: scenarioRecorder);
                // #168: this path builds the server (whose resume re-runs rule/spell resolution) after
                // Launch attached the log - push any drops it just produced into the visible summary.
                RuleLoadWarnings.FlushPending();
                if (legacySaveNotice != null) RuleLoadWarnings.PostNotice(legacySaveNotice);
                scenarioServer.OnGameEnded += result =>
                {
                    WriteReplayForGameOver();
                    renderer.ShowGameOver(result);
                };
            };
        }
        catch (ScenarioCompileException ex)
        {
            Console.WriteLine($"Scenario error: {ex.Message}");
            Environment.Exit(1);
        }
    }

    try
    {
        renderer.Run();
    }
    catch (Exception ex)
    {
        WriteReplayIfAny(); // #452: before the wait below - the player may close the terminal instead of pressing Enter
        WriteCrash("renderer.Run() threw", ex);
        Console.Error.WriteLine("Press Enter to exit.");
        Console.ReadLine();
        throw;
    }
    finally
    {
        // #452: Quit to Desktop and the window's close button end the loop without ExitGame, so a game still
        // on the table is written here (a no-op when it was already written and nothing happened since).
        WriteReplayIfAny();
        // App exit: send the polite delist so the entry vanishes now, not at TTL (#271), and wait for
        // the router to drop the port mapping - the process is about to end, so a background removal
        // would die with it.
        StopListing(blocking: true);
        // #412: a game still running at exit was abandoned - by Quit to Desktop or by closing the window.
        // Then mark the session as cleanly ended and make one bounded (2s) attempt to send what's queued;
        // anything unsent is spooled for the next launch.
        GameAnalyticsSession.Current?.Abandoned(renderer.CloseRequested ? "quit" : "close");
        UsageAnalytics.Shutdown();
        // Display toggles flipped by hotkey (N/T/V) never pass through the Options panel's save.
        FdgRaylib.Rendering.ViewSettings.Persist();
    }
}
