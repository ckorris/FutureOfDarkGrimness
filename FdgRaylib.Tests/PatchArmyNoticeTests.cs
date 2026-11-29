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
            "Army 'Patch Behind' was built on OPR v3.6.0; re-forge it to update to OPR v3.6.1",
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
            "Loaded Patch.fdgarmy - Army 'Patch Behind' was built on OPR v3.6.0; re-forge it to update to OPR v3.6.1")));
        list.Book.Version = Build361;
        Assert.That(ArmyForgeScreen.LoadedStatus(list, "Patch.fdgarmy", Build361),
            Is.EqualTo((EForgeStatusKind.Success, "Loaded Patch.fdgarmy")));
    }
}
