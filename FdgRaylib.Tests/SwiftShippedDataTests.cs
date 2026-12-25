using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FDG;
using FDG.ArmyBuilding;
using FDG.Data;
using FDG.Rules.Definitions;
using FDG.Rules.Dispatch;
using FDG.Rules.Foundation;
using FDG.Rules.Serialization;
using FDG.Utilities;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #498 - Swift ("This model may ignore the Slow rule."), over the shipped JSON. The engine's
// SwiftRuleIntegrationTests prove the mechanism (Effect.IgnoreRule("Slow") at the move hook); these pin that the
// supplement and every bundled book author it that way - and no longer as the Strider copy it was until this item.
[TestFixture]
public class SwiftShippedDataTests
{
    private static IReadOnlyList<SpecialRuleDefinition> Supplement() =>
        BookRuleSupplement.LoadDefinitions(File.ReadAllText(
            Path.Combine(ShippedBooks.Directory, "GdfRuleSupplement.json")));

    private static SpecialRuleDefinition Definition(string name) => Supplement().Single(r => r.Name == name);

    private static void AssertIgnoresSlowAndNothingElse(SpecialRuleDefinition rule, string where)
    {
        Assert.That(rule.Activated, Is.Empty, where);
        HookEntry entry = rule.Passive.Single();
        Assert.That(entry.HookID, Is.EqualTo(EHookID.Movement_OnMoveActionDeclared),
            $"{where}: the hook Slow's penalties are emitted at - a suppressor anywhere else cancels nothing.");
        Assert.That(entry.Condition, Is.InstanceOf<Condition.Always>(), where);
        Assert.That(entry.Seat, Is.EqualTo(ERuleSeat.Actor), where);
        Assert.That(entry.Effect, Is.InstanceOf<Effect.IgnoreRule>(), where);
        Assert.That(((Effect.IgnoreRule)entry.Effect).RuleName, Is.EqualTo(CoreRuleCatalog.Slow.Name), where);
    }

    [Test]
    public void Swift_IgnoresTheSlowRule_AndSaysNothingAboutTerrain()
    {
        SpecialRuleDefinition rule = Definition("Swift");
        AssertIgnoresSlowAndNothingElse(rule, "supplement");
        Assert.That(rule.Description, Is.EqualTo("This model may ignore the Slow rule."));
    }

    [Test]
    public void TheAuraAndTheBuff_ConferSwift()
    {
        var aura = (Effect.Aura)Definition("Swift Aura").Passive.Single().Effect;
        Assert.That(aura.RuleName, Is.EqualTo("Swift"));

        var buff = (Effect.AddRule)Definition("Swift Buff").Activated.Single().Effect;
        Assert.That(buff.RuleName, Is.EqualTo("Swift"));
        Assert.That(buff.Scope, Is.EqualTo(ELifetime.NextTrigger), "'gets Swift once'");
    }

    [Test]
    public void EveryBundledBookThatEmbedsSwift_EmbedsTheSameDefinition()
    {
        var books = new List<string>();
        foreach (string path in Directory.GetFiles(ShippedBooks.Directory, "*" + BookFile.EXTENSION_WITH_PERIOD))
        {
            BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(path), RuleJson.Options)!;
            SpecialRuleDefinition? swift = book.RuleDefinitions.SingleOrDefault(r => r.Name == "Swift");
            if (swift == null) continue;
            books.Add(Path.GetFileNameWithoutExtension(path));
            AssertIgnoresSlowAndNothingElse(swift, Path.GetFileName(path));
        }

        Assert.That(books, Is.EquivalentTo(new[]
        {
            "AoF-Dwarves", "AoF-Halflings", "AoF-HavocDwarves", "AoF-OssifiedUndead", "AoF-SkyCityDwarves",
            "AoF-VolcanicDwarves", "DwarfGuilds", "RobotLegions",
        }), "the books that reference Swift - a book joining or leaving this list is a re-bake to look at.");
    }

    [Test]
    public void ASlowUnitWithTheShippedSwift_AdvancesTheBaseDistance()
    {
        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        RuleResolver resolver = CoreRuleCatalog.CreateResolver();
        resolver.RegisterOrReplace(Definition("Swift"));
        var evaluator = new RuleEvaluator(new ProbabilisticDiceRoller(), ruleResolver: resolver);

        var model = new ModelData(baseRadiusInches: 0.5f, weapons: new List<Weapon>(),
            initialPosition: new Position(), gameDataStore: store);
        var unit = new UnitData(new PlayerID(Guid.NewGuid()), "Berserkers", quality: 4, defense: 4,
            modelBindings: new List<DataBinding<ModelData>>
                { store.GetDataBinding<ModelData>(store.Create(model)) });
        unit.AttachRuleDefinition(new ResolvedRule("Slow", CoreRuleCatalog.Slow));

        Assert.That(MovementRuleQueries.EffectiveMoveShootDistance(unit, evaluator),
            Is.EqualTo(GameWideConstants.MOVE_SHOOT_DISTANCE_INCHES - 2f).Within(0.001f), "control: Slow alone.");

        unit.AttachRuleDefinition(new ResolvedRule("Swift", Definition("Swift")));

        Assert.That(MovementRuleQueries.EffectiveMoveShootDistance(unit, evaluator),
            Is.EqualTo(GameWideConstants.MOVE_SHOOT_DISTANCE_INCHES).Within(0.001f));
    }
}
