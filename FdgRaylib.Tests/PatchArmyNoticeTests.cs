using FDG;
using FDG.ArmyBuilding;
using FDG.Network.Connection;
using FDG.Network.Connection.Lobby;
using FDG.Players;
using FdgRaylib.Rendering;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #482 (plan D6, Chris 2026-11-28): an army built on OPR v3.6.0 fielded in a v3.6.1 build gets an amber, NON-blocking
// patch-level line - in the lobby roster and on opening it in the Forge - distinct from the #440 legacy line for an
// older minor. Pinned against explicit stamps so it holds whatever OprRulesVersion.CurrentStamp says today (#483 is
// what bumps it to v3.6.1 and switches the line on for every 3.6.0 list).
[TestFixture]
public class PatchArmyNoticeTests
{
    private const string Build361 = "OPR v3.6.1";

    private static LobbyPlayerInfoSummary Slot(ArmyListSummary summary) =>
        new("player", summary, ETeamOption.Team1, EPlayerType.Local, new ConnectionID(Guid.NewGuid()),
            new PlayerID(Guid.NewGuid()));

    [Test]
    public void TheLobby_ShowsThePatchLine_ForA360Army_TheLegacyLineForA35One_AndNothingForA361One()
    {
        var players = new[]
        {
            Slot(new ArmyListSummary(true, "Old Guard", "Demo", 1000, GameSystems.GrimdarkFuture, "OPR v3.5.3")),
            Slot(new ArmyListSummary(true, "Patch Behind", "Demo", 1000, GameSystems.GrimdarkFuture, "OPR v3.6.0")),
            Slot(new ArmyListSummary(true, "Fresh", "Demo", 1000, GameSystems.GrimdarkFuture, Build361)),
        };

        Assert.That(LobbyScreen.LegacyArmyNotices(players, Build361), Is.EqualTo(new[]
        {
            "Army 'Old Guard' was built for OPR v3.5.3; it plays with 3.6 rules",
            "Army 'Patch Behind' was built on OPR v3.6.0; it keeps the army rules and points of that version",
        }));
    }

    [Test]
    public void OpeningA360List_InTheForge_IsANotice_NotAnError()
    {
        BuiltArmyFile list = new()
        {
            Name = "Patch Behind", Faction = "Demo", PointsLimit = 1000,
            Book = new BookFile { Name = "Demo", Faction = "Demo", Version = "OPR v3.6.0" },
            Selections = new BuilderList { Name = "Patch Behind", BookName = "Demo" },
        };

        Assert.That(ArmyForgeScreen.LoadedStatus(list, "Patch.fdgarmy", Build361), Is.EqualTo((EForgeStatusKind.Notice,
            "Loaded Patch.fdgarmy - Army 'Patch Behind' was built on OPR v3.6.0; it keeps the army rules and points of that version")));
        list.Book.Version = Build361;
        Assert.That(ArmyForgeScreen.LoadedStatus(list, "Patch.fdgarmy", Build361),
            Is.EqualTo((EForgeStatusKind.Success, "Loaded Patch.fdgarmy")));
    }
    // #483: the notice switches on when OprRulesVersion.CurrentStamp moves to 3.6.1. These run against the LIVE stamp, so
    // they fail if a rules bump forgets the stamp (a 3.6.0 list would then read as current) or ships a stale list.
    [Test]
    public void AgainstTheLiveStamp_A360ArmyGetsThePatchLine_AndA3Point5ArmyTheLegacyLine()
    {
        string current = OprRulesVersion.CurrentStamp;
        string[] patchBehind = { "Army 'Behind' was built on OPR v3.6.0; it keeps the army rules and points of that version" };
        var players = new[]
        {
            Slot(new ArmyListSummary(true, "Behind", "Demo", 1000, GameSystems.GrimdarkFuture, "OPR v3.6.0")),
            Slot(new ArmyListSummary(true, "Now", "Demo", 1000, GameSystems.GrimdarkFuture, current)),
        };

        Assert.That(LobbyScreen.LegacyArmyNotices(players), Is.EqualTo(patchBehind));
        Assert.That(LobbyScreen.LegacyArmyNotices(new[]
        {
            Slot(new ArmyListSummary(true, "Old", "Demo", 1000, GameSystems.GrimdarkFuture, "OPR v3.5.3")),
        }), Is.EqualTo(new[] { "Army 'Old' was built for OPR v3.5.3; it plays with 3.6 rules" }));
    }

    [Test]
    public void EveryTrackedArmyList_IsOnTheLiveStamp_SoNoneRaisesANotice()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))) dir = dir.Parent;
        if (dir is null) { Assert.Ignore("Source tree not reachable from the test output."); return; }

        // Tracked lists only: untracked ones are the owner's own, and may legitimately be a patch behind.
        var psi = new System.Diagnostics.ProcessStartInfo("git", "ls-files -- armies")
        { WorkingDirectory = dir.FullName, RedirectStandardOutput = true, RedirectStandardError = true };
        using var git = System.Diagnostics.Process.Start(psi);
        string files = git!.StandardOutput.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0) { Assert.Ignore("git not available."); return; }

        var behind = new List<string>();
        int seen = 0;
        foreach (string rel in files.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(f => f.EndsWith(".fdgarmy")))
        {
            seen++;
            string json = File.ReadAllText(Path.Combine(dir.FullName, rel));
            if (FdgRaylib.Cli.ArmyLoader.LegacyNotice(json) is { } line) behind.Add($"{rel}: {line}");
        }
        // #462 deleted the 8 FdgLab/armies twins (merged into the 3.6.1 branch 2026-11-29); the lab reads these.
        Assert.That(seen, Is.GreaterThan(30), "expected the 32 catalog lists");
        Assert.That(behind, Is.Empty);
    }
}
