using FDG.ArmyBuilding;
using FDG.SaveLoad;
using FdgRaylib.Cli;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #440 - the `--reforge` dev tool that rebuilt the Random Army catalog and the FdgLab pool against the 3.6 books.
// Pins the parts that make its output trustworthy: the bracket read from a catalog file name, the closeness that
// ranks a nearest fit, the edition change end to end (recovered picks, recompiled stats, reopenable in the Forge),
// and the bracket fit's cut/add order.
[TestFixture]
public class ArmyReforgeTests
{
    [TestCase("1k - Ogres.fdgarmy", 1000)]
    [TestCase("2k - Orks - Horde Mixed.fdgarmy", 2000)]
    [TestCase("Wormhole Demons of Change 1k.fdgarmy", 1000)]
    [TestCase("High Elf Fleets 2k  - Caster-Heavy.fdgarmy", 2000)]
    [TestCase("4k - Alien Hives.fdgarmy", 4000)]
    [TestCase("Dummies.fdgarmy", null)]
    public void TheBracketComesFromTheFileName(string file, int? bracket) =>
        Assert.That(ArmyReforge.BracketFromFileName(file), Is.EqualTo(bracket));

    private static RosterUnit Warriors(string rifle, int rifleRange, int cost) => new()
    {
        Id = "warriors", Name = "Warriors", Quality = 4, Defense = 4, BaseModelCount = 5, MinModels = 5, MaxModels = 5,
        BasePointCost = cost,
        Weapons = { new WeaponFileEntry { Name = rifle, Quantity = 5, RangeInches = rifleRange, Attacks = 1 } },
        Sections =
        {
            new UpgradeSection
            {
                Id = "w-heavy", Label = "Replace one " + rifle, Variant = UpgradeVariant.Replace, Affects = UpgradeAffects.One,
                Targets = { rifle },
                Options =
                {
                    new UpgradeOption
                    {
                        Id = "w-heavy-opt", Label = "Heavy Rifle (36\", A1, AP(1))", Cost = 20,
                        WeaponsGained = { new WeaponFileEntry { Name = "Heavy Rifle", Quantity = 1, RangeInches = 36, Attacks = 1, ArmorPenetration = 1 } },
                    },
                },
            },
        },
    };

    private static BookFile Book(string version, string rifle, int cost) => new()
    {
        Name = "Demo Legion", Faction = "Demo Legion", Version = version,
        Units = { Warriors(rifle, 24, cost) },
    };

    [Test]
    public void AnEditionChange_RecoversThePicks_RecompilesTheStats_AndReopensInTheForge()
    {
        // 3.5: "Rifle" + one Heavy Rifle swap. 3.6 renamed the base weapon "Battle Rifle" and repriced the unit, so
        // no pick-set reproduces the saved loadout exactly - the label translation carries the swap across.
        BookFile old = Book("OPR v3.5.3", "Rifle", 100);
        BookFile now = Book("OPR v3.6.0", "Battle Rifle", 90);
        var picks = new BuilderList
        {
            Name = "Demo 1k", BookName = old.Name, PointsLimit = 1000,
            Units = { new BuilderUnit { RosterUnitId = "warriors", ModelCount = 5, Choices = { new UpgradeChoice { SectionId = "w-heavy", OptionId = "w-heavy-opt" } } } },
        };
        BuiltArmyFile saved = ListCompiler.Compile(old, picks);

        ArmyReforge.Report report = ArmyReforge.Reforge("Demo.fdgarmy", saved, new[] { now }, fitBracket: false);

        Assert.That(report.Error, Is.Null);
        Assert.That(report.Unsolved, Is.Zero);
        Assert.That(report.Units.Single().Method, Is.EqualTo("translated"));
        BuiltArmyFile rebuilt = report.Rebuilt!;
        Assert.That(rebuilt.Book!.Version, Is.EqualTo("OPR v3.6.0"), "the embedded book is the new edition");
        Assert.That(rebuilt.Units.Single().Weapons.Select(w => w.Name), Is.EquivalentTo(new[] { "Battle Rifle", "Heavy Rifle" }));
        Assert.That(rebuilt.TotalPoints, Is.EqualTo(110), "3.6 price: 90 + the 20-pt swap");
        Assert.That(EditableSession.Measure(rebuilt)!.Differs, Is.False, "the Forge reopens exactly this army");

        ArmyReforge.Report again = ArmyReforge.Reforge("Demo.fdgarmy", rebuilt, new[] { now }, fitBracket: false);
        Assert.That(again.Recompiled, Is.True, "a file already on the bundled edition recompiles from its own picks");
        Assert.That(again.Rebuilt!.TotalPoints, Is.EqualTo(110));
    }

    // -- #482 (plan D7): a patch-level book change recompiles from the list's own selections ------------------------

    [TestCase("OPR v3.6.0", "OPR v3.6.1", true)]
    [TestCase("OPR v3.6.1", "OPR v3.6.1", true)]
    [TestCase("OPR v3.5.3", "OPR v3.6.1", false)]
    [TestCase(null, "OPR v3.6.1", false)]
    [TestCase("custom", "custom", true)]
    [TestCase("custom", "other", false)]
    public void TheSameRuleset_IsTheSameMajorMinor(string? list, string book, bool same) =>
        Assert.That(ArmyReforge.SameRuleset(list, book), Is.EqualTo(same));

    private static UpgradeOption Gun(string id, string name, int cost, int range = 24, string label = "") => new()
    {
        Id = id, Label = label.Length > 0 ? label : $"{name} ({range}\", A1)", Cost = cost,
        WeaponsGained = { new WeaponFileEntry { Name = name, Quantity = 1, RangeInches = range, Attacks = 1 } },
    };

    /// <summary>A three-model squad whose default gun is <paramref name="gun"/>, with a "Replace any" swap to
    /// <paramref name="option"/> and a rule-only upgrade (no weapon), both under fixed ids.</summary>
    private static RosterUnit Suits(string gun, string option, int cost) => new()
    {
        Id = "suits", Name = "Suits", Quality = 4, Defense = 4, BaseModelCount = 3, MinModels = 3, MaxModels = 3,
        BasePointCost = cost,
        Weapons = { new WeaponFileEntry { Name = gun, Quantity = 3, RangeInches = 18, Attacks = 1 } },
        Sections =
        {
            new UpgradeSection
            {
                Id = "s-swap", Label = "Replace any " + gun, Variant = UpgradeVariant.Replace, Affects = UpgradeAffects.Any,
                Targets = { gun }, Options = { Gun("o-swap", option, 5, 12) },
            },
            new UpgradeSection
            {
                Id = "s-locator", Label = "Upgrade one model with one", Variant = UpgradeVariant.Upgrade,
                Options =
                {
                    new UpgradeOption
                    {
                        Id = "o-locator", Label = "Recon Locator (Scout)", Cost = 15,
                        RulesGained = { new SpecialRuleEntry_Core("Scout") },
                    },
                },
            },
        },
    };

    private static BuilderUnit Pick(string roster, int models, params (string Section, string Option, int Count)[] picks) => new()
    {
        RosterUnitId = roster, ModelCount = models, Id = roster + "-1",
        Choices = picks.Select(p => new UpgradeChoice { SectionId = p.Section, OptionId = p.Option, Count = p.Count }).ToList(),
    };

    [Test]
    public void APatchBehind_RecompilesFromItsOwnPicksById_WhereOnlyTheLabelsMoved()
    {
        // 3.6.1 reworded the option and repriced unit and option; the ids are the same, so the pick is the same pick.
        BookFile old = Book("OPR v3.6.0", "Rifle", 100);
        BookFile now = Book("OPR v3.6.1", "Rifle", 95);
        now.Units[0].Sections[0].Label = "Replace one Rifle each";
        now.Units[0].Sections[0].Options[0].Label = "Heavy Rifle (36\", A1, AP(1), Ignores Cover)";
        now.Units[0].Sections[0].Options[0].Cost = 25;
        BuiltArmyFile saved = ListCompiler.Compile(old, new BuilderList
        {
            Name = "Demo", BookName = old.Name, PointsLimit = 1000, Units = { Pick("warriors", 5, ("w-heavy", "w-heavy-opt", 1)) },
        });

        ArmyReforge.Report report = ArmyReforge.Reforge("Demo.fdgarmy", saved, new[] { now });

        Assert.That(report.Recompiled, Is.True);
        ArmyReforge.UnitLine line = report.Units.Single();
        Assert.That(line.Method, Is.EqualTo("recompiled"));
        Assert.That(line.Notes, Has.Some.Contains("kept by id").And.Some.Contains("Ignores Cover"),
            "the report says what moved under the stable ids");
        BuiltArmyFile rebuilt = report.Rebuilt!;
        Assert.That(rebuilt.Book!.Version, Is.EqualTo("OPR v3.6.1"));
        Assert.That(rebuilt.Selections!.Units.Single().Choices.Single().OptionId, Is.EqualTo("w-heavy-opt"));
        Assert.That(rebuilt.Selections.Units.Single().Id, Is.EqualTo("warriors-1"), "ids carry across untouched");
        Assert.That(rebuilt.TotalPoints, Is.EqualTo(120), "3.6.1 prices: 95 + 25");
        Assert.That(EditableSession.Measure(rebuilt)!.Differs, Is.False, "the Forge reopens exactly this army");
    }

    [Test]
    public void APatchThatSwapsADefaultAndItsOption_RepairsThatUnitOnly_KeepingItsOtherPicks()
    {
        // 3.6.0: default Shredder Rifle, the list swapped ONE for a Fusion Carbine and bought the locator. 3.6.1
        // swapped the default and the option under the same ids (DAO Union Stealth Suits), so re-applying the pick by
        // id would field two Fusion Carbines. The repair keeps the locator and swaps TWO, reproducing the loadout.
        BookFile old = Book("OPR v3.6.0", "Rifle", 100);
        old.Units.Add(Suits("Shredder Rifle", "Fusion Carbine", 160));
        BookFile now = Book("OPR v3.6.1", "Rifle", 100);
        now.Units.Add(Suits("Fusion Carbine", "Shredder Rifle", 170));
        BuiltArmyFile saved = ListCompiler.Compile(old, new BuilderList
        {
            Name = "Demo", BookName = old.Name, PointsLimit = 1000,
            Units =
            {
                Pick("warriors", 5, ("w-heavy", "w-heavy-opt", 1)),
                Pick("suits", 3, ("s-swap", "o-swap", 1), ("s-locator", "o-locator", 1)),
            },
        });

        ArmyReforge.Report report = ArmyReforge.Reforge("Demo.fdgarmy", saved, new[] { now });

        Assert.That(report.Units.Select(u => u.Method), Is.EqualTo(new[] { "recompiled", "repaired" }));
        Assert.That(report.Units[1].Notes, Has.Some.Contains("swapped"));
        BuilderUnit suits = report.Rebuilt!.Selections!.Units.Single(u => u.RosterUnitId == "suits");
        Assert.That(suits.Id, Is.EqualTo("suits-1"));
        Assert.That(suits.Choices.Select(c => (c.SectionId, c.OptionId, c.Count)),
            Is.EquivalentTo(new[] { ("s-locator", "o-locator", 1), ("s-swap", "o-swap", 2) }));
        UnitFileEntry compiled = report.Rebuilt.Units.Single(u => u.Name == "Suits");
        Assert.That(compiled.Weapons.ToDictionary(w => w.Name, w => w.Quantity),
            Is.EquivalentTo(new Dictionary<string, int> { ["Fusion Carbine"] = 1, ["Shredder Rifle"] = 2 }));
        Assert.That(compiled.SpecialRules.Select(r => r.PrintableName), Does.Contain("Scout"), "the locator survived");
        Assert.That(report.FitActions, Is.Empty);
    }

    [Test]
    public void APickWhoseOptionIdIsGone_IsRepairedFromTheSavedLoadout()
    {
        BookFile old = Book("OPR v3.6.0", "Rifle", 100);
        BookFile now = Book("OPR v3.6.1", "Rifle", 100);
        now.Units[0].Sections[0].Options[0].Id = "w-heavy-new";
        BuiltArmyFile saved = ListCompiler.Compile(old, new BuilderList
        {
            Name = "Demo", BookName = old.Name, PointsLimit = 1000, Units = { Pick("warriors", 5, ("w-heavy", "w-heavy-opt", 1)) },
        });

        ArmyReforge.Report report = ArmyReforge.Reforge("Demo.fdgarmy", saved, new[] { now });

        ArmyReforge.UnitLine line = report.Units.Single();
        Assert.That(line.Method, Is.EqualTo("repaired"));
        Assert.That(line.Notes, Has.Some.Contains("is gone"));
        Assert.That(report.Rebuilt!.Selections!.Units.Single().Choices.Single().OptionId, Is.EqualTo("w-heavy-new"));
        Assert.That(report.Rebuilt.Units.Single().Weapons.Select(w => w.Name), Is.EquivalentTo(new[] { "Rifle", "Heavy Rifle" }));
    }

    [Test]
    public void AUnitThePatchRemoved_FallsBackToTheRecoveryChain_AndIsReportedWhenNothingFits()
    {
        BookFile old = Book("OPR v3.6.0", "Rifle", 100);
        old.Units.Add(Suits("Shredder Rifle", "Fusion Carbine", 160));
        BookFile now = Book("OPR v3.6.1", "Rifle", 100);
        BuiltArmyFile saved = ListCompiler.Compile(old, new BuilderList
        {
            Name = "Demo", BookName = old.Name, PointsLimit = 1000,
            Units = { Pick("warriors", 5), Pick("suits", 3) },
        });

        ArmyReforge.Report report = ArmyReforge.Reforge("Demo.fdgarmy", saved, new[] { now });

        Assert.That(report.Units[0].Method, Is.EqualTo("recompiled"));
        Assert.That(report.Units[1].Method, Is.EqualTo("UNSOLVED"));
        Assert.That(report.Units[1].Notes, Has.Some.Contains("is not in book"));
        Assert.That(report.Unsolved, Is.EqualTo(1));
        Assert.That(report.Rebuilt!.Units.Select(u => u.Name), Is.EqualTo(new[] { "Warriors" }));
    }

    [TestCase(1010, true, false)]
    [TestCase(940, false, true)]
    [TestCase(990, false, false)]
    public void AListThePatchMovedOutOfItsBracket_IsReported_NotFitted(int newCost, bool over, bool under)
    {
        // A one-pick list at 990 in a 1k file; 3.6.1 reprices the unit. Even with a pick the fit could cut, nothing
        // is cut or added (D7): the miss is the report's, the curation is Chris's.
        BookFile old = Book("OPR v3.6.0", "Rifle", 970);
        BookFile now = Book("OPR v3.6.1", "Rifle", newCost - 20);
        BuiltArmyFile saved = ListCompiler.Compile(old, new BuilderList
        {
            Name = "Demo", BookName = old.Name, PointsLimit = 1000, Units = { Pick("warriors", 5, ("w-heavy", "w-heavy-opt", 1)) },
        });
        Assert.That(saved.TotalPoints, Is.EqualTo(990));

        ArmyReforge.Report report = ArmyReforge.Reforge("1k - Demo.fdgarmy", saved, new[] { now });

        Assert.That(report.NewTotal, Is.EqualTo(newCost));
        Assert.That(report.FitActions, Is.Empty, "no bracket fit on the same-ruleset path");
        Assert.That(report.OverBracket, Is.EqualTo(over));
        Assert.That(report.UnderBracket, Is.EqualTo(under));
        List<string> lines = ArmyReforge.Format(report).ToList();
        Assert.That(lines.Any(l => l.Contains("OUT OF BRACKET")), Is.EqualTo(over || under), string.Join("\n", lines));
        if (over) Assert.That(lines, Has.Some.Contains("OVER by 10"));
        if (under) Assert.That(lines, Has.Some.Contains("UNDER the 950-1000 band by 10"));
    }

    [Test]
    public void Closeness_PrefersTheRightSize_ThenTheSameWeapons()
    {
        var saved = new UnitFileEntry
        {
            Name = "Warriors", ModelCount = 5,
            Weapons = { new WeaponFileEntry { Name = "Rifle", Quantity = 5, RangeInches = 24, Attacks = 1 } },
        };
        UnitFileEntry Unit(int models, string weapon, int range) => new()
        {
            Name = "Warriors", ModelCount = models,
            Weapons = { new WeaponFileEntry { Name = weapon, Quantity = models, RangeInches = range, Attacks = 1 } },
        };

        double same = ArmyReforge.Closeness(Unit(5, "Rifle", 24), saved);
        double renamed = ArmyReforge.Closeness(Unit(5, "Battle Rifle", 24), saved);
        double melee = ArmyReforge.Closeness(Unit(5, "Sword", 0), saved);
        double smaller = ArmyReforge.Closeness(Unit(3, "Rifle", 24), saved);

        Assert.That(same, Is.GreaterThan(renamed));
        Assert.That(renamed, Is.GreaterThan(melee), "a renamed rifle is closer than a melee weapon");
        Assert.That(renamed, Is.GreaterThan(smaller), "size outranks a weapon name");
    }

    [Test]
    public void TheBracketFit_CutsUpgradesBeforeUnits_AndAddsUpgradesBeforeCopies()
    {
        // Three distinct 110-pt squads, each with a 20-pt swap, so no step trips a copies or 35% force-org line.
        RosterUnit Squad(string id) { RosterUnit u = Warriors("Rifle", 24, 110); u.Id = id; u.Name = id; return u; }
        var book = new BookFile { Name = "Demo Legion", Faction = "Demo Legion", Version = "OPR v3.6.0", Units = { Squad("A"), Squad("B"), Squad("C") } };
        BuilderUnit Unit(string id, bool swapped) => new()
        {
            RosterUnitId = id, ModelCount = 5,
            Choices = swapped ? new() { new UpgradeChoice { SectionId = "w-heavy", OptionId = "w-heavy-opt" } } : new(),
        };

        // 3 x 130 = 390 in a 370 bracket (floor 352): one swap cut lands on 370; a unit cut would overshoot to 260.
        var over = new BuilderList { BookName = book.Name, PointsLimit = 370, Units = { Unit("A", true), Unit("B", true), Unit("C", true) } };
        var cut = new List<string>();
        ArmyReforge.FitBracket(book, over, 370, cut);
        Assert.That(cut, Has.Count.EqualTo(1), string.Join("; ", cut));
        Assert.That(cut[0], Does.StartWith("cut upgrade"));
        Assert.That(ListCompiler.Compile(book, over).TotalPoints, Is.EqualTo(370));

        // 3 x 110 = 330 in a 400 bracket (floor 380): swaps (+20 each) come before a copy, and stop inside the band.
        var under = new BuilderList { BookName = book.Name, PointsLimit = 400, Units = { Unit("A", false), Unit("B", false), Unit("C", false) } };
        var added = new List<string>();
        ArmyReforge.FitBracket(book, under, 400, added);
        Assert.That(added, Is.Not.Empty);
        Assert.That(added, Has.All.StartWith("add upgrade"), string.Join("; ", added));
        Assert.That(ListCompiler.Compile(book, under).TotalPoints, Is.InRange(380, 400));
    }
}
