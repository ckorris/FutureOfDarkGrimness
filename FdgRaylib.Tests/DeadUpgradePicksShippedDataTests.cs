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

    // The whole known population: the Pathfinder Bikers sergeant chain in the four Brothers books that carry the
    // unit. OPR's own 3.6.0 data (checked against the 2026-10-30 Army Forge snapshot of Battle Brothers, not an
    // importer slip): "Replace one Heavy Rifle and Hand Weapon -> Sgt. Heavy Pistol, Sgt. Hand Weapon", on a
    // unit where every option that buys a Heavy Rifle turns the Hand Weapon into a Strike and the one swap that
    // brings the Hand Weapon back ("Replace all Heavy Rifles and Strikes") takes the Heavy Rifle with it. The
    // two "Replace Sgt. ..." sections hang off it. The validator makes a pick there an Error; the data stays as
    // OPR publishes it. A new entry here is an importer or matcher defect until shown otherwise.
    private static readonly string[] KnownDead =
    {
        "Battle Brothers / Pathfinder Bikers",
        "Blood Brothers / Blood Pathfinder Bikers",
        "Dark Brothers / Dark Pathfinder Bikers",
        "Wolf Brothers / Wolf Pathfinder Bikers",
    };

    private static readonly string[] SergeantChain =
    {
        "Replace one Heavy Rifle and Hand Weapon", "Replace Sgt. Heavy Pistol", "Replace Sgt. Hand Weapon",
    };

    [Test]
    public void TheOnlySectionsNoLoadoutCanSatisfy_AreThePathfinderBikersSergeantChain()
    {
        List<string> dead = AllPaths().SelectMany(p => DeadUpgradePicks.NeverApplicable(Load(p)))
            .Select(d => $"{d.Book} / {d.Unit}: {d.SectionLabel}").ToList();

        string[] expected = KnownDead.SelectMany(unit => SergeantChain.Select(s => $"{unit}: {s}")).ToArray();
        Assert.That(dead, Is.EquivalentTo(expected), string.Join("\n  ", dead));
    }

    // The conditional kind is legal data - the validator's Warning tells the player - so this is a canary on
    // the shape of the corpus, plus the case the item was filed on.
    [Test]
    public void PicksStrippedByAnotherPick_AreTheKnownPopulation()
    {
        List<StrippedReplaceSection> stripped =
            AllPaths().SelectMany(p => DeadUpgradePicks.StrippedByAnotherPick(Load(p))).ToList();

        Assert.That(stripped, Has.Count.EqualTo(2630), "census drift - re-run --dead-upgrades --stripped");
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
