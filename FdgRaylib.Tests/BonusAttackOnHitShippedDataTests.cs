using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FDG.ArmyBuilding;
using FDG.Rules.Definitions;
using FDG.Rules.Foundation;
using FDG.Rules.Serialization;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #499 - the "may roll +1 attack with that weapon" family over the shipped JSON: Primal, Bloodborn, Clan Warrior,
// Predator, Predator Fighter, Predator Shooter (GDF file), Royal Warrior (AoF file) and their Enhanced deltas. The
// engine's BonusAttackOnHitRuleIntegrationTests prove the mechanism (a follow-up batch that still has to hit, never
// chaining); these pin that the data authors every one of them with Effect.AddBonusAttackOnHit and none with the
// extra HIT it used until this item, with the book text verbatim, and that the bundled books embed the same.
[TestFixture]
public class BonusAttackOnHitShippedDataTests
{
    private const string Gdf = "GdfRuleSupplement.json";
    private const string Aof = "AofRuleSupplement.json";

    private const string Attacking = "For each unmodified roll of 6 to hit when attacking, this model may roll +1 " +
        "attack with that weapon. This rule doesn't apply to newly generated attacks.";

    private static SpecialRuleDefinition Shipped(string file, string name) =>
        BookRuleSupplement.LoadDefinitions(File.ReadAllText(Path.Combine(ShippedBooks.Directory, file)))
            .Single(r => r.Name == name);

    private static readonly Condition OnASix = new Condition.UnmodifiedRollEquals(6);
    private static readonly Condition Melee = new Condition.IsMelee();

    private static IEnumerable<TestCaseData> Bases()
    {
        yield return new TestCaseData(Gdf, "Primal", OnASix, Attacking);
        yield return new TestCaseData(Gdf, "Bloodborn", OnASix, Attacking);
        yield return new TestCaseData(Gdf, "Clan Warrior", OnASix, Attacking);
        yield return new TestCaseData(Gdf, "Predator", OnASix, Attacking);
        yield return new TestCaseData(Aof, "Royal Warrior", OnASix, Attacking);
        yield return new TestCaseData(Gdf, "Predator Fighter", new Condition.And(Melee, OnASix),
            Attacking.Replace("when attacking", "in melee"));
        yield return new TestCaseData(Gdf, "Predator Shooter", new Condition.And(new Condition.Not(Melee), OnASix),
            Attacking.Replace("when attacking", "when shooting"));
    }

    [TestCaseSource(nameof(Bases))]
    public void TheBaseRule_EarnsOneFollowUpAttackPerNaturalSix(string file, string name, Condition gate, string text)
    {
        SpecialRuleDefinition rule = Shipped(file, name);

        Assert.That(rule.Description, Is.EqualTo(text));
        Assert.That(rule.Activated, Is.Empty);
        Assert.That(rule.Passive.Single(), Is.EqualTo(new HookEntry(EHookID.Shooting_OnHitRollComplete, gate,
            new Effect.AddBonusAttackOnHit(OnRollValue: 6, Count: 1), ELifetime.ThisAttack)));
    }

    [TestCase(Gdf, "Primal")]
    [TestCase(Gdf, "Bloodborn")]
    [TestCase(Gdf, "Clan Warrior")]
    [TestCase(Gdf, "Predator")]
    [TestCase(Aof, "Royal Warrior")]
    public void TheEnhancedRule_AddsTheSuccessfulFives(string file, string x)
    {
        SpecialRuleDefinition rule = Shipped(file, $"Enhanced {x}");

        Assert.That(rule.Passive.Single(), Is.EqualTo(new HookEntry(EHookID.Shooting_OnHitRollComplete,
            new Condition.And(new Condition.UnitHasRule(x), new Condition.UnmodifiedRollHits(5)),
            new Effect.AddBonusAttackOnHit(OnRollValue: 5, Count: 1), ELifetime.ThisAttack)));
    }

    // "may roll +1 attack" is never an automatic hit: no shipped rule whose text says so may use AddExtraHit, in the
    // supplements or in any bundled book's embedded copy.
    [Test]
    public void NoRuleThatSaysRollAnAttack_IsAuthoredAsAnExtraHit()
    {
        var offenders = new List<string>();
        var carriers = new SortedSet<string>(StringComparer.Ordinal);

        void Check(string where, IEnumerable<SpecialRuleDefinition> rules)
        {
            foreach (SpecialRuleDefinition rule in rules)
            {
                string text = rule.Description ?? string.Empty;
                bool saysAttack = text.Contains("may roll +1 attack", StringComparison.Ordinal)
                    || text.Contains("it gets extra attacks on", StringComparison.Ordinal);
                if (!saysAttack) continue;

                IEnumerable<Effect> effects = rule.Passive.Select(entry => entry.Effect);
                if (effects.Any(effect => effect is Effect.AddExtraHit)) offenders.Add($"{where}: {rule.Name}");
                if (effects.Any(effect => effect is Effect.AddBonusAttackOnHit)) carriers.Add(where);
            }
        }

        foreach (string file in new[] { Gdf, Aof })
            Check(file, BookRuleSupplement.LoadDefinitions(File.ReadAllText(Path.Combine(ShippedBooks.Directory, file))));
        foreach (string path in Directory.GetFiles(ShippedBooks.Directory, "*" + BookFile.EXTENSION_WITH_PERIOD))
        {
            BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;
            Check(Path.GetFileNameWithoutExtension(path), book.RuleDefinitions);
        }

        Assert.That(offenders, Is.Empty);
        Assert.That(carriers, Is.EquivalentTo(new[]
        {
            Gdf, Aof, "AlienHives", "AoF-DarkElves", "AoF-DragonEmpire", "AoF-Saurians", "BloodBrothers",
            "BloodPrimeBrothers", "EternalDynasty", "RatmenClans", "SaurianStarhosts",
        }), "the files that carry the family - a book joining or leaving this list is a re-bake to look at.");
    }
}
