using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FDG;
using FDG.ArmyBuilding;
using FDG.Data;
using FDG.GameModel;
using FDG.Rules.Definitions;
using FDG.Rules.Dispatch;
using FDG.Rules.Dispatch.Contexts;
using FDG.Rules.Foundation;
using FDG.SaveLoad;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #432 - the OPR 3.6 range-conditional army-rule family as SHIPPED in GdfRuleSupplement.json / AofRuleSupplement.json.
// The mechanics are pinned engine-side (RangeConditionalOffensive/Defensive/MoraleRuleIntegrationTests,
// RangeFamily36RuleIntegrationTests, RangeConditional36ConditionTests) against hand-built copies of these definitions
// (RangeConditional36Definitions); this fixture pins that the authored JSON is exactly those shapes - entry for entry,
// the 9"/6" pair in each rule's data - with the 3.6.0 book text verbatim, that the 3.5 Boost family is gone (and a list
// still naming one loads with the "not implemented" diagnostic), and drives a few shipped rules through the real
// evaluator and queries (the guard BoostRuleCompositionTests used to give the Boost family).
// #479 (OPR 3.6.1): the defensive, morale and range-debuff halves dropped "from over 9"/6" away" for "as long as they
// haven't activated and moved during their activation this round" - Not(TokenPresent(MovedThisRound)); their shapes and
// texts here are the 3.6.1 ones (engine twin: NotMoved361Definitions / NotMoved361RuleIntegrationTests).
// #478 (OPR 3.6.1): the offensive half dropped "shoots/charges enemies over 9"/6" away" for "shoots/charges the closest
// valid target" - attackingClosestValidTarget; Targeting Visor / Buccaneer became the new Brutal Gunner's "extra hit on 6
// when shooting the closest valid target" (engine twin: ClosestTarget361Definitions / ClosestTarget361RuleIntegrationTests).
[TestFixture]
public class RangeConditional36ShippedDataTests
{
    private static string BooksDirectory => Path.Combine(AppContext.BaseDirectory, "Assets", "Books");

    private static List<SpecialRuleDefinition> Load(string fileName) =>
        BookRuleSupplement.LoadDefinitions(File.ReadAllText(Path.Combine(BooksDirectory, fileName)));

    private static SpecialRuleDefinition Shipped(string file, string name) => Load(file).Single(r => r.Name == name);

    private const string Gdf = "GdfRuleSupplement.json";
    private const string Aof = "AofRuleSupplement.json";

    // #478: the 3.6.1 offensive gate.
    private static readonly Condition Attacking = new Condition.AttackingClosestValidTarget();
    private static readonly Condition MostModels = new Condition.MostModelsHaveThisRule();
    // #479: the 3.6.1 gate, and "shooting/charging" (any distance) for the -1 to hit family.
    private static readonly Condition NotMoved = new Condition.Not(new Condition.TokenPresent(TokenType.MovedThisRound));
    private static readonly Condition ShotOrCharged = new Condition.IsShootingOrCharging();

    // #478: the 3.6.1 offensive texts.
    private const string ExtraHitText =
        "When this model shoots/charges the closest valid target, unmodified result of 6 to hit deal 1 extra hit " +
        "(only the original hit counts as a 6 for special rules).";
    private const string ApText = "When this model shoots/charges the closest valid target, its weapons get AP(+1).";
    private const string ExtraWoundText =
        "When this model shoots/charges the closest valid target, unmodified results of 1 to block hits from weapons " +
        "deal 1 extra wound.";
    private const string PickText =
        "When this unit is activated, pick one effect: until the end of the activation, when shooting/charging the " +
        "closest valid target, all models with this rule in it either get AP(+1) on their weapons or get +1 to hit rolls.";
    private const string GunnerText =
        "When this model shoots the closest valid target, unmodified result of 6 to hit deal 1 extra hit (only the " +
        "original hit counts as a 6 for special rules).";
    // #479: the 3.6.1 texts. OPR's "-1 to hit rolls ." is normalised (#436 D-whitespace); the -1 family keeps OPR's
    // "during their activation round" (its siblings print "activation this round" - same meaning).
    private const string MinusHitText =
        "If most models in this unit have this rule, as long as they haven't activated and moved during their " +
        "activation round, enemy units shooting/charging them get -1 to hit rolls.";
    private const string PlusDefenseText =
        "If most models in this unit have this rule, as long as they haven't activated and moved during their " +
        "activation this round, they get +1 to Defense rolls.";
    private const string WardText =
        "When a unit where most models have this rule takes wounds, roll one die for each. If the wound was from a " +
        "spell, then it is ignored on a 2+. If the wound was not from a spell, and the models haven't activated and " +
        "moved during their activation this round, then it is ignored on a 6+ instead.";
    private const string ShroudText =
        "If most models in this unit have this rule, as long as they haven't activated and moved during their " +
        "activation this round, when they are targeted by an enemy unit for shooting/charging, the enemy unit gets " +
        "-4\"/-2\" range to a min. of 6\".";
    private const string MoraleText =
        "If most models in this unit have this rule, as long as they haven't activated and moved during their " +
        "activation this round, they get +1 to Morale Test rolls.";
    private const string ReachText = "This model gets +4\"/+2\" range when shooting/charging.";
    private const string MoveText = "Moves +1\" when using Advance, and +2\" when using Rush/Charge.";

    private static HookEntry[] ExtraHit() => new[]
    {
        new HookEntry(EHookID.Shooting_OnHitRollComplete, new Condition.And(Attacking, new Condition.UnmodifiedRollEquals(6)),
            new Effect.AddExtraHit(6, 1), ELifetime.ThisAttack),
    };

    private static HookEntry[] Ap() => new[]
    {
        new HookEntry(EHookID.Shooting_OnHitRollComplete, Attacking, new Effect.RollModifier(ERollKind.Save, -1),
            ELifetime.ThisAttack),
    };

    private static HookEntry[] PlusHit() => new[]
    {
        new HookEntry(EHookID.Shooting_OnHitRollModifier, Attacking, new Effect.RollModifier(ERollKind.Hit, 1),
            ELifetime.ThisAttack),
    };

    private static HookEntry[] ExtraWound() => new[]
    {
        new HookEntry(EHookID.Shooting_OnSaveRollComplete, Attacking, new Effect.AddExtraWound(1, 1),
            ELifetime.ThisAttack),
    };

    // #478: Brutal Gunner; 3.6.1's Targeting Visor and Buccaneer (their EFFECT changed from +1 to hit over 9").
    private static HookEntry[] Gunner() => new[]
    {
        new HookEntry(EHookID.Shooting_OnHitRollComplete,
            new Condition.And(new Condition.Not(new Condition.IsMelee()),
                new Condition.And(Attacking, new Condition.UnmodifiedRollEquals(6))),
            new Effect.AddExtraHit(6, 1), ELifetime.ThisAttack),
    };

    // --- #479: the 3.6.1 shapes -----------------------------------------------------------------------------------

    private static HookEntry[] MinusHit() => new[]
    {
        new HookEntry(EHookID.Shooting_OnHitRollModifier,
            new Condition.And(ShotOrCharged, new Condition.And(NotMoved, MostModels)),
            new Effect.RollModifier(ERollKind.Hit, -1), ELifetime.ThisAttack, ERuleSeat.Subject),
    };

    private static HookEntry[] PlusDefense() => new[]
    {
        new HookEntry(EHookID.Shooting_OnHitRollComplete, new Condition.And(NotMoved, MostModels),
            new Effect.RollModifier(ERollKind.Save, 1), ELifetime.ThisAttack, ERuleSeat.Subject),
    };

    private static HookEntry[] Ward() => new[]
    {
        new HookEntry(EHookID.Shooting_OnSaveRollComplete, new Condition.And(new Condition.IsSpell(), MostModels),
            new Effect.IgnoreWoundOnRoll(2), ELifetime.ThisAttack, ERuleSeat.Subject),
        new HookEntry(EHookID.Shooting_OnSaveRollComplete,
            new Condition.And(new Condition.IsNotSpell(), new Condition.And(NotMoved, MostModels)),
            new Effect.IgnoreWoundOnRoll(6), ELifetime.ThisAttack, ERuleSeat.Subject),
    };

    private static HookEntry[] Shroud() => new[]
    {
        new HookEntry(EHookID.Shooting_OnRangeCheck, new Condition.And(NotMoved, MostModels),
            new Effect.RangeModifier(-4, 6, -2), ELifetime.ThisActivation, ERuleSeat.Subject),
    };

    private static HookEntry[] Morale() => new[]
    {
        new HookEntry(EHookID.Morale_OnPreMoraleTest, new Condition.And(NotMoved, MostModels),
            new Effect.RollModifier(ERollKind.Morale, 1), ELifetime.ThisActivation),
    };

    private static HookEntry[] Reach() => new[]
    {
        new HookEntry(EHookID.Shooting_OnRangeCheck, new Condition.Always(), new Effect.RangeModifier(4, 0, 2),
            ELifetime.ThisActivation),
    };

    private static HookEntry[] Move() => new[]
    {
        MoveBonus(EActionType.Advance, 1f), MoveBonus(EActionType.Rush, 2f), MoveBonus(EActionType.Charge, 2f),
    };

    private static HookEntry MoveBonus(EActionType action, float inches) =>
        new(EHookID.Movement_OnMoveActionDeclared, new Condition.ActionTypeIs(action),
            new Effect.MovementBonus(action, inches, 0f), ELifetime.ThisActivation);

    // file, name, the 3.6.1 book text, scope, the passive entries.
    private static IEnumerable<TestCaseData> PassiveRules()
    {
        foreach (string name in new[] { "Brutal Gunner", "Targeting Visor" })
            yield return Case(Gdf, name, GunnerText, ERuleScope.Unit, Gunner());
        yield return Case(Aof, "Buccaneer", GunnerText, ERuleScope.Unit, Gunner());
        foreach (string name in new[] { "Devout", "Ferocious", "Brutal" })
            yield return Case(Gdf, name, ExtraHitText, ERuleScope.Unit, ExtraHit());
        yield return Case(Aof, "Lucky", ExtraHitText, ERuleScope.Unit, ExtraHit());
        foreach (string name in new[] { "Havocbound", "Piercing Warrior" })
            yield return Case(Gdf, name, ApText, ERuleScope.Unit, Ap());
        foreach (string name in new[] { "Infected", "Warbound", "Violent" })
            yield return Case(Gdf, name, ExtraWoundText, ERuleScope.Weapon, ExtraWound());
        yield return Case(Aof, "Destroyer", ExtraWoundText, ERuleScope.Weapon, ExtraWound());
        foreach (string name in new[] { "Changebound", "Machine-Fog", "Screened" })
            yield return Case(Gdf, name, MinusHitText, ERuleScope.Unit, MinusHit());
        yield return Case(Aof, "Empyrean Spirit", MinusHitText, ERuleScope.Unit, MinusHit());
        foreach (string name in new[] { "Guarded", "Sturdy" })
            yield return Case(Gdf, name, PlusDefenseText, ERuleScope.Unit, PlusDefense());
        foreach (string name in new[] { "Knightborn", "Warding" })
            yield return Case(Gdf, name, WardText, ERuleScope.Unit, Ward());
        yield return Case(Aof, "Angelic Blessing", WardText, ERuleScope.Unit, Ward());
        foreach (string name in new[] { "Darkborn", "Shadowborn", "Shrouded" })
            yield return Case(Gdf, name, ShroudText, ERuleScope.Unit, Shroud());
        yield return Case(Aof, "Wild Veil", ShroudText, ERuleScope.Unit, Shroud());
        foreach (string name in new[] { "Hive Bond", "Hold the Line", "Valiant" })
            yield return Case(Gdf, name, MoraleText, ERuleScope.Unit, Morale());
        foreach (string name in new[] { "Highborn", "Extra Reach" })
            yield return Case(Gdf, name, ReachText, ERuleScope.Unit, Reach());
        yield return Case(Aof, "Royal Legion", ReachText, ERuleScope.Unit, Reach());
        foreach (string name in new[] { "Lustbound", "Scurry" })
            yield return Case(Gdf, name, MoveText, ERuleScope.Unit, Move());
    }

    private static TestCaseData Case(string file, string name, string text, ERuleScope scope, HookEntry[] entries) =>
        new TestCaseData(file, name, text, scope, entries).SetArgDisplayNames(name);

    [TestCaseSource(nameof(PassiveRules))]
    public void TheShippedDefinition_IsTheTestedShape_WithThe36Text(string file, string name, string text,
        ERuleScope scope, HookEntry[] entries)
    {
        SpecialRuleDefinition rule = Shipped(file, name);

        Assert.That(rule.Passive, Is.EqualTo(entries), "entry for entry - hook, condition, effect, lifetime, seat");
        Assert.That(rule.Activated, Is.Empty);
        Assert.That(rule.Scope, Is.EqualTo(scope));
        Assert.That(rule.EngineArgumentCount, Is.EqualTo(0), "the 9\"/6\" pair is the condition's data, not an argument");
        Assert.That(rule.Valence, Is.EqualTo(EValence.Positive));
        Assert.That(rule.Description, Is.EqualTo(text), "the book text, verbatim");
    }

    [TestCase(Gdf, "Versatile Warrior")]
    [TestCase(Gdf, "Watchborn")]
    [TestCase(Aof, "Vinci Tech")]
    public void ThePickRules_OfferAPOrHit_GatedOnTheClosestValidTarget(string file, string name)
    {
        SpecialRuleDefinition pick = Shipped(file, name);

        Assert.That(pick.Description, Is.EqualTo(PickText));
        Assert.That(pick.Passive, Is.Empty, "the rule itself is only the activation pick");
        Assert.That(pick.Activated.Select(a => (a.TriggerHook, a.Cost, a.Label, a.Effect)), Is.EqualTo(new[]
        {
            (EHookID.Activation_OnActivationStart, (Cost)new Cost.OncePerActivation(), "AP(+1)",
                (Effect)new Effect.AddRule($"{name} (Piercing)", ELifetime.ThisActivation)),
            (EHookID.Activation_OnActivationStart, (Cost)new Cost.OncePerActivation(), "+1 to hit",
                (Effect)new Effect.AddRule($"{name} (Precision)", ELifetime.ThisActivation)),
        }));
        Assert.That(pick.Activated.Select(a => a.TargetSelector.TargetAffinity), Is.All.EqualTo(ETargetAffinity.Self));

        Assert.That(Shipped(file, $"{name} (Piercing)").Passive, Is.EqualTo(Ap()));
        Assert.That(Shipped(file, $"{name} (Precision)").Passive, Is.EqualTo(PlusHit()));
        // #478: the engine-authored helper texts follow the 3.6.1 condition.
        Assert.That(Shipped(file, $"{name} (Piercing)").Description,
            Is.EqualTo("AP(+1) when shooting/charging the closest valid target, for this activation."));
        Assert.That(Shipped(file, $"{name} (Precision)").Description,
            Is.EqualTo("+1 to hit rolls when shooting/charging the closest valid target, for this activation."));
    }

    // #478: OPR 3.6.1 removed Precision Marksman (and its Enhanced copy) from every book - Targeting Visor and Buccaneer
    // now alias Brutal Gunner. Deleted, not aliased (3.6.0 armies embed their own copies).
    [Test]
    public void PrecisionMarksman_IsGone_BrutalGunnerShips()
    {
        IEnumerable<string> names = Load(Gdf).Concat(Load(Aof)).Select(r => r.Name);
        Assert.That(names, Has.None.Contains("Precision Marksman"));
        Assert.That(names, Has.Member("Brutal Gunner").And.Member("Enhanced Brutal Gunner"));
    }

    [Test]
    public void VersatileWarriorAuraAndBuff_GrantTheRule()
    {
        SpecialRuleDefinition aura = Shipped(Gdf, "Versatile Warrior Aura");
        Assert.That(aura.Passive.Single().Effect, Is.EqualTo(new Effect.Aura("Versatile Warrior")));
        Assert.That(aura.Description, Is.EqualTo("This model and its unit get Versatile Warrior."));

        SpecialRuleDefinition buff = Shipped(Gdf, "Versatile Warrior Buff");
        ActivatedAbility ability = buff.Activated.Single();
        Assert.That(ability.TriggerHook, Is.EqualTo(EHookID.Activation_OnBeforeAttackAction));
        Assert.That(ability.TargetSelector.TargetAffinity, Is.EqualTo(ETargetAffinity.Friend));
        Assert.That(ability.TargetSelector.RangeInches, Is.EqualTo(12f));
        Assert.That(ability.Effect, Is.EqualTo(new Effect.AddRule("Versatile Warrior", ELifetime.NextTrigger)));
        Assert.That(buff.Description, Is.EqualTo("Once per activation, before attacking, pick one friendly unit " +
            "within 12\", which gets Versatile Warrior once (next time the effect would apply)."));
    }

    // --- the Boost family is gone --------------------------------------------------------------------------------

    private static IEnumerable<string> EverySupplementSource()
    {
        yield return Path.Combine(BooksDirectory, Gdf);
        yield return Path.Combine(BooksDirectory, Aof);
        // #435: no per-book override ships since the 3.6 sweep (every entry was moot), so the folder may be absent.
        string overrides = Path.Combine(BooksDirectory, "AofBookOverrides");
        if (!Directory.Exists(overrides)) yield break;
        foreach (string file in Directory.EnumerateFiles(overrides, "*.json"))
            yield return file;
    }

    [Test]
    public void NoBoostDefinitionShips_ButTheFeatHelpers()
    {
        // The Feat helpers are not the 3.5 Boost mechanic: "Speed Feat" etc. grant them for one activation.
        string[] helpers = { "Speed Feat Boost", "Precision Feat Boost", "Piercing Feat Boost" };
        List<string> boosts = EverySupplementSource()
            .SelectMany(path => BookRuleSupplement.LoadDefinitions(File.ReadAllText(path)))
            .Select(r => r.Name)
            .Where(n => n.EndsWith(" Boost") || n.EndsWith(" Boost Aura") || n.EndsWith(" Boost Buff"))
            .ToList();

        Assert.That(boosts, Is.EquivalentTo(helpers), "OPR 3.6 dropped every X Boost / X Boost Aura / X Boost Buff");
    }

    [Test]
    public void TheOverrides_NoLongerShadowThe36Texts()
    {
        foreach (string path in EverySupplementSource().Where(p => p.Contains("AofBookOverrides")))
        {
            Assert.That(BookRuleSupplement.LoadDefinitions(File.ReadAllText(path)).Select(r => r.Name),
                Has.None.EqualTo("Melee Shrouding").And.None.EqualTo("Lustbound"),
                $"{Path.GetFileName(path)}: 3.6 AoF prints the common Melee Shrouding / Lustbound");
        }

        Assert.That(Load(Aof).Select(r => r.Name), Has.None.EqualTo("Shadowborn"),
            "Shadowborn lives in the GDF file - GDF books name it too and bake against that file alone");
    }

    [Test]
    public void AListStillNamingABoost_LoadsWithANotImplementedDiagnostic()
    {
        // A list compiled against today's data (catalog + both supplements, no embedded copies) that still names two
        // 3.5 Boost rules beside their base rule: each Boost degrades to the #168 "not implemented" drop, the base rule
        // attaches, and the army builds.
        var army = new ArmyListFile
        {
            Name = "2k - Battle Sisters (saved under 3.5)",
            Faction = "Blessed Sisters",
            Units =
            {
                new UnitFileEntry
                {
                    Name = "Sisters", ModelCount = 5, Quality = 4, Defense = 4,
                    SpecialRules =
                    {
                        new SpecialRuleEntry_Core("Devout"),
                        new SpecialRuleEntry_Core("Devout Boost"),
                        new SpecialRuleEntry_Core("Devout Boost Aura"),
                    },
                    Weapons = { new WeaponFileEntry { Name = "Rifle", Quantity = 5, Attacks = 1, RangeInches = 24 } },
                },
            },
        };

        var drops = new List<RuleDrop>();
        void Capture(RuleDrop drop) => drops.Add(drop);
        UnitData unit;
        RuleDiagnostics.OnRuleDropped += Capture;
        try
        {
            GameDataStore store = GameDataStore.GameDataStoreBuilder.GetDefault();
            RuleResolver resolver = CoreRuleCatalog.CreateResolver();
            foreach (SpecialRuleDefinition definition in Load(Gdf).Concat(Load(Aof)))
                resolver.RegisterOrReplace(definition);
            ArmyListRuleResolution.RegisterEmbeddedDefinitions(resolver, army);
            GameBootstrap.CreateArmy(new PlayerID(Guid.NewGuid()), army, store, resolver);
            unit = store.GetAllValues<UnitData>().Single();
        }
        finally
        {
            RuleDiagnostics.OnRuleDropped -= Capture;
        }

        Assert.That(drops.Select(d => d.RuleName), Is.EquivalentTo(new[] { "Devout Boost", "Devout Boost Aura" }));
        Assert.That(drops.Select(d => d.Reason), Is.All.EqualTo(ERuleDropReason.Unimplemented));
        Assert.That(unit.RuleDefinitions.Select(r => r.Definition.Name), Has.Member("Devout"),
            "the 3.6 base rule still attaches");
    }

    // --- shipped rules through the real evaluator and queries --------------------------------------------------

    private sealed class World
    {
        public readonly GameDataStore Store = GameDataStore.GameDataStoreBuilder.GetDefault();
        public readonly RuleEvaluator Evaluator = new(new ProbabilisticDiceRoller());

        public UnitData Unit(params SpecialRuleDefinition[] rules)
        {
            var model = new ModelData(0.5f, new List<Weapon>(), new Position(0, 0), Store);
            var unit = new UnitData(new PlayerID(Guid.NewGuid()), "Unit", quality: 4, defense: 4,
                modelBindings: new List<DataBinding<ModelData>> { Store.GetDataBinding<ModelData>(Store.Create(model)) });
            foreach (SpecialRuleDefinition rule in rules) unit.AttachRuleDefinition(new ResolvedRule(rule.Name, rule));
            return unit;
        }
    }

    private static void StampMoved(UnitData unit) =>
        unit.Tokens.AddToken(FDG.Rules.Tokens.TokenDefinitionCatalog.Create(TokenType.MovedThisRound));

    [Test]
    public void ShippedChangebound_ReachesTheHitRoll_OnlyWhileUnmoved()
    {
        // The hook matters: a Hit delta emitted after the dice are rolled would net zero at every distance.
        var world = new World();
        UnitData attacker = world.Unit();
        UnitData daemons = world.Unit(Shipped(Gdf, "Changebound"));

        int NetHit(HitRollModifierContext context)
        {
            var sink = new RollModifierSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(context, RuleParticipant.Actor(attacker),
                RuleParticipant.Subject(daemons, models: HeroStatRules.LivingModels(daemons))));
            return sink.Net(ERollKind.Hit);
        }

        Assert.That(NetHit(new HitRollModifierContext(attacker, daemons, 10f)), Is.EqualTo(-1));
        Assert.That(NetHit(new HitRollModifierContext(attacker, daemons, 3f)), Is.EqualTo(-1), "no distance gate");
        Assert.That(NetHit(new HitRollModifierContext(attacker, daemons, 0.5f, IsMelee: true, IsCharging: true,
            ChargeOriginDistanceInches: 2f)), Is.EqualTo(-1), "a charge from any distance");
        Assert.That(NetHit(new HitRollModifierContext(attacker, daemons, 0.5f, IsMelee: true)), Is.EqualTo(0),
            "a strike-back is neither shooting nor charging");
        StampMoved(daemons);
        Assert.That(NetHit(new HitRollModifierContext(attacker, daemons, 10f)), Is.EqualTo(0), "moved: nothing");
    }

    // #479: a 3.6.0 copy of Changebound - exactly what every bundled .fdgbook embeds until the #481 re-bake, and what a
    // 3.6.0 .fdgarmy keeps for good - still parses and still evaluates on the 9"/6" gate (attackedFromOver stays in the
    // engine; plan section 3, #478 note).
    private const string Legacy360Changebound = """
        [ { "name": "Changebound",
            "passive": [ { "hookID": "Shooting_OnHitRollModifier",
              "condition": { "kind": "and",
                "left": { "kind": "attackedFromOver", "shootInches": 9, "chargeInches": 6 },
                "right": { "kind": "mostModelsHaveThisRule" } },
              "effect": { "kind": "rollModifier", "rollKind": "Hit", "delta": -1 },
              "lifetime": "ThisAttack", "seat": "Subject" } ],
            "activated": [], "scope": "Unit", "engineArgumentCount": 0, "valence": "Positive",
            "description": "If most models in this unit have this rule, enemy units shooting/charging them from over 9\"/6\" away get -1 to hit rolls." } ]
        """;

    [Test]
    public void ALegacy360EmbeddedCopy_StillLoadsAndEvaluates_OnTheNineSixGate()
    {
        var world = new World();
        UnitData attacker = world.Unit();
        UnitData daemons = world.Unit(BookRuleSupplement.LoadDefinitions(Legacy360Changebound).Single());

        int NetHit(float distance)
        {
            var sink = new RollModifierSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(new HitRollModifierContext(attacker, daemons, distance),
                RuleParticipant.Actor(attacker), RuleParticipant.Subject(daemons, models: HeroStatRules.LivingModels(daemons))));
            return sink.Net(ERollKind.Hit);
        }

        Assert.That(NetHit(10f), Is.EqualTo(-1));
        Assert.That(NetHit(8f), Is.EqualTo(0), "the 3.6.0 copy keeps its own 3.6.0 behaviour");
        StampMoved(daemons);
        Assert.That(NetHit(10f), Is.EqualTo(-1), "and knows nothing of the 3.6.1 moved gate");
    }

    // #478: shipped Brutal and Enhanced Brutal through the real evaluator - the base only at the closest valid target,
    // the Enhanced arm everywhere else, never both.
    [Test]
    public void ShippedBrutalAndEnhancedBrutal_OneExtraHitPerSix_ClosestOrNot_NeverTwo()
    {
        var world = new World();
        UnitData target = world.Unit();
        UnitData orcs = world.Unit(Shipped(Gdf, "Brutal"));
        UnitData veterans = world.Unit(Shipped(Gdf, "Brutal"), Shipped(Gdf, "Enhanced Brutal"));

        float Extra(UnitData attacker, bool closest)
        {
            var sink = new HitInjectionSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(
                new HitRollCompleteContext(attacker, target, new DiceResults(new float[] { 0, 0, 0, 0, 0, 1 }), 12f,
                    ClosestValidTarget: closest),
                RuleParticipant.Actor(attacker), RuleParticipant.Subject(target)));
            return sink.TotalExtraHits;
        }

        Assert.Multiple(() =>
        {
            Assert.That(Extra(orcs, closest: true), Is.EqualTo(1f), "the closest valid target, at any range");
            Assert.That(Extra(orcs, closest: false), Is.EqualTo(0f));
            Assert.That(Extra(veterans, closest: true), Is.EqualTo(1f), "once");
            Assert.That(Extra(veterans, closest: false), Is.EqualTo(1f), "always");
        });
    }

    // #478 correction (0c): the SHIPPED Targeting Visor and Buccaneer through the real evaluator - 3.6.1 took away their
    // "+1 to hit when shooting at enemies over 9"" and gave them Brutal Gunner's extra hit at the closest valid target
    // (shooting only). Replaces the engine twin's TargetingVisor_No361PlusOneToHit, which ran a copy authored without
    // the +1 and so could not fail.
    [TestCase(Gdf, "Targeting Visor")]
    [TestCase(Aof, "Buccaneer")]
    public void ShippedTargetingVisorAndBuccaneer_NoPlusOneOverNine_ExtraHitAtTheClosest(string file, string name)
    {
        var world = new World();
        UnitData target = world.Unit();
        UnitData gunners = world.Unit(Shipped(file, name));

        int NetHit(float distance)
        {
            var sink = new RollModifierSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(new HitRollModifierContext(gunners, target, distance),
                RuleParticipant.Actor(gunners), RuleParticipant.Subject(target)));
            return sink.Net(ERollKind.Hit);
        }

        float Extra(bool closest, bool melee = false)
        {
            var sink = new HitInjectionSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(
                new HitRollCompleteContext(gunners, target, new DiceResults(new float[] { 0, 0, 0, 0, 0, 1 }),
                    melee ? 0.5f : 12f, IsMelee: melee, IsCharging: melee, ClosestValidTarget: closest),
                RuleParticipant.Actor(gunners), RuleParticipant.Subject(target)));
            return sink.TotalExtraHits;
        }

        Assert.Multiple(() =>
        {
            Assert.That(NetHit(12f), Is.EqualTo(0), "no +1 to hit over 9\" any more");
            Assert.That(Extra(closest: true), Is.EqualTo(1f), "an extra hit on a 6 at the closest valid target");
            Assert.That(Extra(closest: false), Is.EqualTo(0f));
            Assert.That(Extra(closest: true, melee: true), Is.EqualTo(0f), "shooting only");
        });
    }

    // #480 review (finding 1): the RE-BAKED books' own embedded Targeting Visor / Buccaneer pairs - what an army compiled
    // from them carries - read the closest-target fact for a shot and not for a charge (shooting only; the Enhanced
    // complement is always true in melee), so the defender chooser, the charge preview and the charge log say nothing
    // about closeness for them.
    [TestCase("DAOUnion.fdgbook", "Targeting Visor")]
    [TestCase("AoF-SkyCityDwarves.fdgbook", "Buccaneer")]
    public void TheBakedGunnerPairs_ReadTheFactForAShot_NotForACharge(string book, string name)
    {
        var file = System.Text.Json.JsonSerializer.Deserialize<BookFile>(
            File.ReadAllText(Path.Combine(BooksDirectory, book)), FDG.Rules.Serialization.RuleJson.Options)!;
        SpecialRuleDefinition baseRule = file.RuleDefinitions.Single(r => r.Name == name);
        SpecialRuleDefinition enhanced = file.RuleDefinitions.Single(r => r.Name == "Enhanced " + name);
        UnitData unit = new World().Unit(baseRule, enhanced);

        Assert.Multiple(() =>
        {
            Assert.That(ConditionReadership.ClosestTargetReaders(unit, resolver: null, melee: false),
                Is.EqualTo(new[] { name, "Enhanced " + name }));
            Assert.That(ConditionReadership.ClosestTargetReaders(unit, resolver: null, melee: true), Is.Empty);
        });
    }

    // #478: a 3.6.0 copy of Brutal - what every bundled .fdgbook embeds until the #481 re-bake and a 3.6.0 .fdgarmy keeps
    // for good - still parses and evaluates on its 9" gate, and ignores the 3.6.1 closest-target fact.
    private const string Legacy360Brutal = """
        [ { "name": "Brutal",
            "passive": [ { "hookID": "Shooting_OnHitRollComplete",
              "condition": { "kind": "and",
                "left": { "kind": "attackingFromOver", "shootInches": 9, "chargeInches": 6 },
                "right": { "kind": "unmodifiedRollEquals", "dieValue": 6 } },
              "effect": { "kind": "addExtraHit", "onRollValue": 6, "count": 1 },
              "lifetime": "ThisAttack", "seat": "Actor" } ],
            "activated": [], "scope": "Unit", "engineArgumentCount": 0, "valence": "Positive",
            "description": "When this model shoots/charges enemies over 9\"/6\" away, unmodified result of 6 to hit deal 1 extra hit (only the original hit counts as a 6 for special rules)." } ]
        """;

    [Test]
    public void ALegacy360OffensiveCopy_StillLoadsAndEvaluates_OnTheNineInchGate()
    {
        var world = new World();
        UnitData target = world.Unit();
        UnitData orcs = world.Unit(BookRuleSupplement.LoadDefinitions(Legacy360Brutal).Single());

        float Extra(float distance, bool closest)
        {
            var sink = new HitInjectionSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(
                new HitRollCompleteContext(orcs, target, new DiceResults(new float[] { 0, 0, 0, 0, 0, 1 }), distance,
                    ClosestValidTarget: closest),
                RuleParticipant.Actor(orcs), RuleParticipant.Subject(target)));
            return sink.TotalExtraHits;
        }

        Assert.That(Extra(10f, closest: false), Is.EqualTo(1f), "over 9\": the 3.6.0 copy keeps its own behaviour");
        Assert.That(Extra(8f, closest: true), Is.EqualTo(0f), "and knows nothing of the 3.6.1 closest target");
    }

    [Test]
    public void ShippedHiveBond_AddsOneToEveryMoraleTest_OnlyWhileUnmoved()
    {
        var world = new World();
        UnitData swarm = world.Unit(Shipped(Gdf, "Hive Bond"));

        int NetMorale(PreMoraleTestContext context)
        {
            var sink = new RollModifierSink();
            sink.ApplyFrom(world.Evaluator.EvaluateAll(context, RuleParticipant.Actor(swarm)));
            return sink.Net(ERollKind.Morale);
        }

        Assert.That(NetMorale(new PreMoraleTestContext(swarm, ShotFromInches: 10f)), Is.EqualTo(1));
        Assert.That(NetMorale(new PreMoraleTestContext(swarm, ShotFromInches: 3f)), Is.EqualTo(1));
        Assert.That(NetMorale(new PreMoraleTestContext(swarm)), Is.EqualTo(1),
            "a test no attack triggered (a spell's, Mind Control's) - 3.6.1 has no qualifier");
        StampMoved(swarm);
        Assert.That(NetMorale(new PreMoraleTestContext(swarm, ShotFromInches: 10f)), Is.EqualTo(0));
    }

    [Test]
    public void ShippedDarkbornAndHighborn_FoldIntoRangeAndChargeReach()
    {
        var world = new World();
        UnitData shooter = world.Unit();
        UnitData darkborn = world.Unit(Shipped(Gdf, "Darkborn"));
        UnitData elves = world.Unit(Shipped(Gdf, "Highborn"));
        var rifle = new Weapon("Rifle", 24f, 1, 0);

        Assert.That(RangeRuleQueries.EffectiveRange(shooter, rifle, darkborn, world.Evaluator), Is.EqualTo(20f));
        Assert.That(RangeRuleQueries.EffectiveRange(shooter, new Weapon("Pistol", 9f, 1, 0), darkborn,
            world.Evaluator), Is.EqualTo(6f));
        Assert.That(MovementRuleQueries.EffectiveChargeDistanceAgainst(shooter, darkborn, 12f, world.Evaluator),
            Is.EqualTo(10f));
        Assert.That(RangeRuleQueries.EffectiveRange(elves, rifle, shooter, world.Evaluator), Is.EqualTo(28f));
        Assert.That(RangeRuleQueries.OwnChargeRangeDelta(elves, world.Evaluator), Is.EqualTo(2f));

        // #479: "as long as they haven't activated and moved" - a moved Darkborn unit is shot at full range.
        StampMoved(darkborn);
        Assert.That(RangeRuleQueries.EffectiveRange(shooter, rifle, darkborn, world.Evaluator), Is.EqualTo(24f));
        Assert.That(MovementRuleQueries.EffectiveChargeDistanceAgainst(shooter, darkborn, 12f, world.Evaluator),
            Is.EqualTo(12f));
    }
}
