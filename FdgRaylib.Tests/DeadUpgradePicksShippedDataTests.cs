using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FDG.ArmyBuilding;
using FDG.Rules.Serialization;
using FDG.SaveLoad;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #461 — corpus audit for dead upgrade picks, over EVERY bundled book (GDF and AoF; the #324 per-target check
// in ForgeCrossSectionReplaceShippedDataTests walks the GDF books only, which is how AoF's "Banshee Cries" got
// past it). Same walk as `--dead-upgrades FdgRaylib/Assets/Books`.
//
// "Dead" is asked of ListCompiler loadout by loadout (DeadUpgradePicks), never of a string compare: a
// string-level scan of the 3.6.0 corpus flags 733 sections, almost all plural / "2x" / item-bundle spellings
// the real matcher handles.
[TestFixture]
public class DeadUpgradePicksShippedDataTests
{
    private static IEnumerable<string> AllPaths() =>
        Directory.EnumerateFiles(ShippedBooks.Directory, "*" + BookFile.EXTENSION_WITH_PERIOD).OrderBy(p => p);

    private static BookFile Load(string path) =>
        JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;

    // None. The one population the audit found - the Pathfinder Bikers sergeant chain in Battle, Blood, Dark and
    // Wolf Brothers, which OPR's 3.6.0 and 3.6.1 data target at a "Heavy Rifle and Hand Weapon" pair no biker loadout holds -
    // is corrected at import to "Heavy Rifle and Strike" (the engine's OprDataCorrections says why). An entry
    // here is an importer or matcher defect, or OPR data that needs the same argument, until shown otherwise.
    [Test]
    public void NoSection_InAnyBook_IsOneNoLoadoutCanSatisfy()
    {
        List<string> dead = AllPaths().SelectMany(p => DeadUpgradePicks.NeverApplicable(Load(p)))
            .Select(d => d.ToString()).ToList();

        Assert.That(dead, Is.Empty, string.Join("\n  ", dead));
    }

    // The correction is in the shipped books, not just the importer: the sergeant swap lands on a biker loadout
    // that holds a Heavy Rifle, and the foot Pathfinders - same OPR package - keep the published wording.
    [Test]
    public void ThePathfinderBikersSergeantSwap_IsTheCorrectedOne_InAllFourBooks()
    {
        foreach (string name in new[] { "BattleBrothers", "BloodBrothers", "DarkBrothers", "WolfBrothers" })
        {
            BookFile book = Load(AllPaths().Single(p => Path.GetFileNameWithoutExtension(p) == name));
            UpgradeSection bikers = book.Units.Single(u => u.Name.EndsWith("Pathfinder Bikers"))
                .Sections.Single(s => s.Id == "KdpDRSHe");
            Assert.That(bikers.Targets, Is.EqualTo(new[] { "Heavy Rifle", "Strike" }), name);
            Assert.That(bikers.Label, Is.EqualTo("Replace one Heavy Rifle and Strike"), name);

            UpgradeSection foot = book.Units.Single(u => u.Name.EndsWith("Pathfinders"))
                .Sections.Single(s => s.Label == "Replace one Heavy Rifle and Hand Weapon");
            Assert.That(foot.Targets, Is.EqualTo(new[] { "Heavy Rifle", "Hand Weapon" }), name);
        }
    }

    // The conditional kind is legal data - the validator's Warning tells the player - so this is a canary on
    // the shape of the corpus, plus the case the item was filed on.
    // 2642 on the 3.6.0 books, 2623 on 3.6.1 (#481 re-bake, counted at the merge with #461): -19, all OPR data
    // changes in the 3.6.1 deep diff - Werewolf Champion loses two sections (-9), DAO Union Hover Tank's two-weapon
    // swap becomes "Replace Twin Homing HE-Missile Array" (-8), Hive Lord's "Great Smashing Club and 2x Claws"
    // becomes "Replace 4x Claws" (-2).
    [Test]
    public void PicksStrippedByAnotherPick_AreTheKnownPopulation()
    {
        List<StrippedReplaceSection> stripped =
            AllPaths().SelectMany(p => DeadUpgradePicks.StrippedByAnotherPick(Load(p))).ToList();

        Assert.That(stripped, Has.Count.EqualTo(2623), "census drift - re-run --dead-upgrades --stripped");
        Assert.That(stripped.Select(s => s.ToString()), Has.Some.EqualTo(
            "Human Defense Force / Combat Bikers: 'Replace one Battle Rifle and Strike' applies nothing once " +
            "'Replace all Battle Rifles and Strikes -> Pistol (12\", A1, Assault), Heavy Lance (A1, Shred)' is taken"));
    }

    // #324's assertion, on all 88 books: every Replace target names something its unit can hold.
    [Test]
    public void EveryReplaceTarget_InEveryBook_NamesSomethingItsUnitCanHold()
    {
        var unmatched = new List<string>();
        foreach ((BookFile book, RosterUnit roster, UpgradeSection section, string target) in ReplaceTargets())
            if (!Holdable(roster).Any(name => ListCompiler.TargetMatches(name, Bare(target))))
                unmatched.Add($"{book.Name}/{roster.Name}/\"{section.Label}\" targets \"{target}\"");

        Assert.That(unmatched, Is.Empty, string.Join("\n  ", unmatched));
    }

    // The "-ies" plural rule exists for one target; if a re-import adds more, look at them.
    [Test]
    public void TheIesPluralRule_ChangesExactlyOneTarget()
    {
        var viaIes = new SortedSet<string>();
        foreach ((BookFile book, RosterUnit roster, UpgradeSection _, string target) in ReplaceTargets())
        {
            string bare = Bare(target);
            if (!bare.EndsWith("ies", StringComparison.OrdinalIgnoreCase)) continue;
            string singular = bare[..^3] + "y";
            if (Holdable(roster).Any(name => string.Equals(name.Trim(), singular, StringComparison.OrdinalIgnoreCase))
                && !Holdable(roster).Any(name => string.Equals(name.Trim(), bare, StringComparison.OrdinalIgnoreCase)))
                viaIes.Add($"{book.Name}/{roster.Name}/{target}");
        }

        Assert.That(viaIes, Is.EqualTo(new[] { "Ghostly Undead/Banshees/Banshee Cries" }));
    }

    // The fixed unit itself: "Replace all Banshee Cries" used to compile to no Haunting Howl at 0 pts.
    [Test]
    public void GhostlyUndeadBanshees_ReplaceAllBansheeCries_LandsAndIsCharged()
    {
        BookFile book = AllPaths().Select(Load).Single(b => b.Name == "Ghostly Undead");
        RosterUnit roster = book.Units.Single(u => u.Name == "Banshees");
        UpgradeSection section = roster.Sections.Single(s => s.Label == "Replace all Banshee Cries");

        var unit = new BuilderUnit { RosterUnitId = roster.Id, ModelCount = roster.BaseModelCount };
        unit.Choices.Add(new UpgradeChoice { SectionId = section.Id, OptionId = section.Options[0].Id, Count = 1 });
        var unapplied = new List<UnappliedReplace>();
        UnitFileEntry compiled = ListCompiler.CompileUnitDetailed(book, unit, unapplied).Unit;

        Assert.Multiple(() =>
        {
            Assert.That(unapplied, Is.Empty);
            Assert.That(compiled.Weapons.Where(w => w.Name == "Haunting Howl").Sum(w => w.Quantity),
                Is.EqualTo(roster.BaseModelCount));
            Assert.That(compiled.Weapons.Any(w => w.Name == "Banshee Cry"), Is.False);
            Assert.That(compiled.PointCost, Is.EqualTo(roster.BasePointCost + section.Options[0].Cost));
        });
    }

    private static IEnumerable<(BookFile, RosterUnit, UpgradeSection, string)> ReplaceTargets()
    {
        foreach (string path in AllPaths())
        {
            BookFile book = Load(path);
            foreach (RosterUnit roster in book.Units)
                foreach (UpgradeSection section in roster.Sections)
                    if (section.Variant == UpgradeVariant.Replace)
                        foreach (string target in section.Targets)
                            yield return (book, roster, section, target);
        }
    }

    // "2x Rapid Shard Cannon" -> "Rapid Shard Cannon" (#261).
    private static string Bare(string target)
    {
        string t = target.Trim();
        int x = t.IndexOf("x ", StringComparison.Ordinal);
        return x > 0 && int.TryParse(t[..x], out _) ? t[(x + 2)..].Trim() : t;
    }

    // Every name the unit can ever carry: its base loadout plus anything any option grants, bundles included.
    private static List<string> Holdable(RosterUnit roster)
    {
        var names = new List<string>();
        void AddItems(IEnumerable<ItemEntry> items)
        {
            foreach (ItemEntry item in items)
            {
                names.Add(item.Name);
                if (item.Weapons != null) names.AddRange(item.Weapons.Select(w => w.Name));
            }
        }

        names.AddRange(roster.Weapons.Select(w => w.Name));
        AddItems(roster.Items);
        foreach (UpgradeOption option in roster.Sections.SelectMany(s => s.Options))
        {
            names.AddRange(option.WeaponsGained.Select(w => w.Name));
            AddItems(option.ItemsGained);
        }
        return names;
    }
}
