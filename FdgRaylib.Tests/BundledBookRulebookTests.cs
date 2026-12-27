using System;
using System.Collections.Generic;
using System.Linq;
using FDG.Rules.Definitions;
using FDG.Rules.Dispatch;
using FDG.SaveLoad;
using FdgRaylib.Import;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #354 - the two rules a live game reported as "not implemented" (Heavy Impact on Ripjawdactyl Riders,
// Vengeance on Royal Guard / ONIs) were implemented, authored and embedded in their books; the LISTS
// were saved before those commits and froze a copy of the book's definitions without them. The engine
// half of the backfill is pinned by ArmyRulebookBackfillIntegrationTests against a stub rulebook; this
// pins the app half against the REAL shipped assets - that the faction on a saved army actually finds
// its book on disk, and that the book actually carries the definition the stale list is missing.
[TestFixture]
public class BundledBookRulebookTests
{
    private static readonly (string Faction, string Rule, string Unit)[] ReportedCases =
    {
        ("Saurian Starhost", "Heavy Impact", "Ripjawdactyl Riders"),
        ("Eternal Dynasty", "Vengeance", "Royal Guard"),
    };

    [TearDown]
    public void ClearInstalledRulebook() => CurrentRulebook.Installed = null;

    [Test]
    public void EveryReportedCase_ResolvesThroughTheBundledBook()
    {
        BundledBookRulebook.Install();

        foreach ((string faction, string rule, string unit) in ReportedCases)
        {
            IReadOnlyList<SpecialRuleDefinition> definitions = CurrentRulebook.DefinitionsForFaction(faction);

            Assert.That(definitions.Select(d => d.Name), Does.Contain(rule),
                $"the bundled {faction} book must define {rule} - it is what a list too old to carry " +
                $"the definition backfills from ({unit} loses the rule otherwise).");
            Assert.That(CurrentRulebook.Defines(rule), Is.True,
                $"{rule} must also be known rulebook-wide, so a list with no matching faction reports " +
                "'this list is outdated' rather than 'not implemented'.");
        }
    }

    [Test]
    public void AStaleList_LoadsTheRuleItIsTooOldToDefine()
    {
        // The shipped shape of the reported bug: unit rule reference present, definition absent.
        BundledBookRulebook.Install();

        ArmyListFile stale = new ArmyListFile
        {
            Name = "Saurian Starhost 3k",
            Faction = "Saurian Starhost",
            Units =
            {
                new UnitFileEntry
                {
                    Name = "Ripjawdactyl Riders", ModelCount = 3, Quality = 4, Defense = 4,
                    SpecialRules = { new SpecialRuleEntry_CoreNumeric("Heavy Impact", 3) },
                    Weapons = { new WeaponFileEntry { Name = "Claws", Quantity = 3, Attacks = 2 } },
                },
            },
        };

        Assert.That(ArmyRuleAudit.Audit(stale).Drops, Is.Empty,
            "with the bundled book consulted, the saved list fields Heavy Impact(3) again.");
    }

    // #378: four AoF faction names collide with GDF books. The game system routes the lookup - and an
    // ABSENT system means GDF, so every pre-#378 army keeps finding the book it always found.
    [Test]
    public void CollidingDisciplesFaction_RoutesByGameSystem()
    {
        BundledBookRulebook.Install();

        var gdf = CurrentRulebook.DefinitionsForFaction("Change Disciples");
        var aof = CurrentRulebook.DefinitionsForFaction("Change Disciples", FDG.ArmyBuilding.GameSystems.AgeOfFantasy);

        Assert.That(gdf, Is.Not.Empty);
        Assert.That(aof, Is.Not.Empty);
        // Both books define the Changebound family (a GDF-origin name AoF's Empyrean Spirit clones),
        // so the discriminator must be a name only the AoF book embeds: its units reference the AoF
        // regimental Musician, which no GDF Change Disciples unit carries.
        Assert.That(aof.Select(d => d.Name), Does.Contain("Musician"),
            "the AoF Change Disciples book embeds the regimental Musician");
        Assert.That(gdf.Select(d => d.Name), Does.Not.Contain("Musician"),
            "the GDF book of the same name must stay the GDF book");
    }

    // #437: OPR 3.6 renamed books (OprBookNames). Whichever generation the bundled book is (3.5 until #438
    // re-bakes, 3.6 after), a list naming either generation finds it - a 3.6 share import and a 3.5 saved army -
    // and the now-shared "Daemons of X" name still splits by game system.
    [TestCase("Saurian Starhost", "Saurian Starhosts", null)]
    [TestCase("Wormhole Daemons of War", "Daemons of War", null)]
    [TestCase("Rift Daemons of War", "Daemons of War", FDG.ArmyBuilding.GameSystems.AgeOfFantasy)]
    public void ARenamedBook_IsFoundUnderEitherName(string name35, string name36, string? system)
    {
        BundledBookRulebook.Install();

        var byOld = CurrentRulebook.DefinitionsForFaction(name35, system);
        var byNew = CurrentRulebook.DefinitionsForFaction(name36, system);

        Assert.That(byOld, Is.Not.Empty, $"the bundled {name36} book backfills a list saved as '{name35}'");
        Assert.That(byNew.Select(d => d.Name), Is.EqualTo(byOld.Select(d => d.Name)), "one book, two names");
    }

    // Each system's answer is the definitions of THAT system's bundled daemon book (told apart by the AoF- file
    // prefix, the bake's naming contract - see ShippedBooks), whichever generation of name it carries.
    [Test]
    public void TheShared36DaemonsName_StillSplitsByGameSystem()
    {
        BundledBookRulebook.Install();

        List<string> DefinitionsOfTheBundled(bool aofFile) => System.IO.Directory
            .EnumerateFiles(ShippedBooks.Directory, "*" + FDG.ArmyBuilding.BookFile.EXTENSION_WITH_PERIOD)
            .Where(p => System.IO.Path.GetFileName(p).StartsWith("AoF-", StringComparison.OrdinalIgnoreCase) == aofFile)
            .Select(p => System.Text.Json.JsonSerializer.Deserialize<FDG.ArmyBuilding.BookFile>(
                System.IO.File.ReadAllText(p), FDG.Rules.Serialization.RuleJson.Options)!)
            .Single(b => FDG.ArmyBuilding.OprBookNames.Current(b.Name, b.GameSystem) == "Daemons of Change")
            .RuleDefinitions.Select(d => d.Name).ToList();

        var gdf = CurrentRulebook.DefinitionsForFaction("Daemons of Change").Select(d => d.Name).ToList();
        var aof = CurrentRulebook.DefinitionsForFaction("Daemons of Change", FDG.ArmyBuilding.GameSystems.AgeOfFantasy)
            .Select(d => d.Name).ToList();

        Assert.That(gdf, Is.Not.Empty);
        Assert.That(gdf, Is.EqualTo(DefinitionsOfTheBundled(aofFile: false)), "a GDF list gets the GDF daemon book");
        Assert.That(aof, Is.EqualTo(DefinitionsOfTheBundled(aofFile: true)), "an AoF list gets the AoF daemon book");
    }

    // #482: OPR 3.6.1 renamed five rules (#477 R9) and the supplements deleted the old names. A 3.6.0 list too old to
    // embed its definitions must still read as an OUTDATED list ("rebuild it"), not as an unimplemented rule - the
    // rule is implemented, under its 3.6.1 name. Only the classification learns the old name; nothing resolves it.
    [TestCase("Anti-Cover", "Ignores Cover")]
    [TestCase("Anti-Regen", "Ignores Regeneration")]
    [TestCase("Anti-Cover Aura", "Ignores Cover Aura")]
    [TestCase("Anti-Cover when Shooting", "Ignores Cover when Shooting")]
    [TestCase("Anti-Cover when Shooting Aura", "Ignores Cover when Shooting Aura")]
    public void ARuleOprRenamedIn361_IsStillDefined_UnderItsOldName(string old, string successor)
    {
        BundledBookRulebook.Install();

        Assert.That(CurrentRulebook.Defines(successor), Is.True, "the 3.6.1 name is in the bundled supplements");
        Assert.That(CurrentRulebook.Defines(old), Is.True, "the 3.6.0 name classifies as an outdated list");
    }

    [Test]
    public void AStale360List_NamingAntiCover_IsReportedOutdated_NotUnimplemented()
    {
        BundledBookRulebook.Install();

        ArmyListFile stale = new ArmyListFile
        {
            Name = "Orcs 2k",
            Faction = "Not A Bundled Faction",
            Units =
            {
                new UnitFileEntry
                {
                    Name = "Grunts", ModelCount = 5, Quality = 4, Defense = 5,
                    Weapons =
                    {
                        new WeaponFileEntry
                        {
                            Name = "Gatling Gun", Quantity = 1, RangeInches = 18, Attacks = 6,
                            SpecialRules = { new SpecialRuleEntry_Core("Anti-Cover") },
                        },
                    },
                },
            },
        };

        RuleDrop drop = ArmyRuleAudit.Audit(stale).Drops.Single(d => d.RuleName == "Anti-Cover");
        Assert.That(drop.Reason, Is.EqualTo(ERuleDropReason.OutdatedList));
    }

    [Test]
    public void AnUnknownFaction_BackfillsNothing_AndDoesNotThrow()
    {
        BundledBookRulebook.Install();

        Assert.That(CurrentRulebook.DefinitionsForFaction("Not A Real Faction"), Is.Empty);
        Assert.That(CurrentRulebook.DefinitionsForFaction(null), Is.Empty);
        Assert.That(CurrentRulebook.Defines("Frobnicate"), Is.False);
    }

    [Test]
    public void Install_IsIdempotent_AndNeverDisplacesAnInstalledSource()
    {
        BundledBookRulebook.Install();
        ICurrentRulebook? first = CurrentRulebook.Installed;

        BundledBookRulebook.Install();

        Assert.That(CurrentRulebook.Installed, Is.SameAs(first));
    }
}
