using System.Collections.Generic;
using System.Linq;
using FDG;
using FDG.Data;
using FDG.Data.Containers;
using FDG.SaveLoad;
using FdgRaylib.Rendering;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #463 — a networked client joining a RESUMED game drew every unit's label and no model base.
//
// The client's renderer is attached to an empty table state, and the host's catch-up then rebuilds the whole
// store through StoreReplay in dependency order: a unit holds bindings to its models, so each model is created
// before its unit, and - unlike a fresh game, where models are created unplaced and positioned later - it
// already has its position, so no position change follows. The renderer registered a model for drawing only
// if its unit could be found at that instant. These drive the real catch-up path (a compiled save's entries
// replayed into an empty store) through PlacedModels, the registry the renderer draws from.
[TestFixture]
public class PlacedModelsTests
{
    private static ArmyListFile[] Armies() =>
        Enumerable.Range(0, 2).Select(i => new ArmyListFile
        {
            Name = $"Army {i}",
            Units = new()
            {
                new UnitFileEntry
                {
                    Name = "Troops", ModelCount = 3, Quality = 4, Defense = 4,
                    Weapons = new() { new WeaponFileEntry { Name = "Rifle", RangeInches = 24, Attacks = 1 } },
                },
            },
        }).ToArray();

    private static ScenarioFile Scenario() => new()
    {
        Name = "Resume with a remote client",
        Round = 2,
        ActivePlayer = 0,
        Settings = new ScenarioSettings { Randomness = "Realistic", DiceSeed = 463 },
        Players = Enumerable.Range(0, 2).Select(i => new ScenarioPlayer
        {
            Army = $"army{i}.fdgarmy",
            Units = new()
            {
                new ScenarioUnit
                {
                    Unit = "Troops",
                    Models = new()
                    {
                        new[] { 20f + i * 10, 20f }, new[] { 21f + i * 10, 20f }, new[] { 22f + i * 10, 20f },
                    },
                },
            },
        }).ToList(),
    };

    // What the host answers a joining client's RequestAllDataMessage with: a loaded save's whole store.
    private static List<ReferenceJsonValuePair> HostCatchUp() =>
        GameSaveSerializer.Load(GameSaveSerializer.Save(ScenarioCompiler.Compile(Scenario(), Armies())))
            .GetAllDataReferencesAsJson();

    // The client: an empty store, the table state over it, and the registry subscribed BEFORE anything arrives.
    private static (GameDataStore Store, TableState Table, PlacedModels Placed) Client()
    {
        GameDataStore store = GameDataStore.GameDataStoreBuilder.GetDefault();
        var table = new TableState(store);
        var placed = new PlacedModels();
        table.Models.OnObjectCreated += placed.Track;
        return (store, table, placed);
    }

    // The premise, pinned: if the catch-up ever stops creating positioned models ahead of their units, this
    // fails and the test below is no longer exercising the bug's shape.
    [Test]
    public void TheCatchUp_CreatesEveryModelPositioned_BeforeItsUnitExists()
    {
        (GameDataStore store, TableState table, _) = Client();
        int created = 0, positionedWithNoUnit = 0;
        table.Models.OnObjectCreated += model =>
        {
            created++;
            bool positioned = model.Position.x != 0f || model.Position.z != 0f;
            bool unitKnown = table.Units.Objects.Any(u => u.Models.Any(m => m.ID == model.ID));
            if (positioned && !unitKnown) positionedWithNoUnit++;
        };

        StoreReplay.Rebuild(store, HostCatchUp());

        Assert.That((created, positionedWithNoUnit), Is.EqualTo((6, 6)));
    }

    [Test]
    public void ModelsThatArriveBeforeTheirUnits_AreAllDrawable_OnceTheCatchUpHasLanded()
    {
        (GameDataStore store, TableState table, PlacedModels placed) = Client();

        StoreReplay.Rebuild(store, HostCatchUp());

        List<(IModel Model, IUnit Unit)> drawn = placed.WithUnits(table).ToList();
        Assert.That(drawn, Has.Count.EqualTo(6), "every model on the table has a base to draw");
        Assert.That(drawn.All(d => d.Unit.Models.Any(m => m.ID == d.Model.ID)), Is.True,
            "each is paired with the unit that owns it");
        Assert.That(drawn.Select(d => d.Unit.PlayerID).Distinct().Count(), Is.EqualTo(2), "both players' models");
    }

    // Mid-catch-up the draw loop may run with models registered and no units yet: nothing to draw, no throw.
    [Test]
    public void AModelWhoseUnitHasNotArrived_IsLeftOut_NotDrawnUnowned()
    {
        (GameDataStore store, TableState table, PlacedModels placed) = Client();
        StoreReplay.Rebuild(store, HostCatchUp());

        var unitless = new TableState(GameDataStore.GameDataStoreBuilder.GetDefault());

        Assert.That(placed.Count, Is.EqualTo(6));
        Assert.That(placed.WithUnits(unitless), Is.Empty);
    }

    // #309's fallback survives: a unit seen once keeps its models drawable through a frame where it is not
    // enumerable.
    [Test]
    public void AUnitSeenOnce_IsRemembered_ForAFrameItIsNotEnumerable()
    {
        (GameDataStore store, TableState table, PlacedModels placed) = Client();
        StoreReplay.Rebuild(store, HostCatchUp());
        Assert.That(placed.WithUnits(table).Count(), Is.EqualTo(6));

        var unitless = new TableState(GameDataStore.GameDataStoreBuilder.GetDefault());

        Assert.That(placed.WithUnits(unitless).Count(), Is.EqualTo(6));
    }

    // The host path (and a client whose catch-up beat the renderer): models and units already there at attach.
    [Test]
    public void ModelsAlreadyOnTheTableAtAttach_AreDrawable()
    {
        GameDataStore store = GameSaveSerializer.Load(
            GameSaveSerializer.Save(ScenarioCompiler.Compile(Scenario(), Armies())));
        var table = new TableState(store);
        var placed = new PlacedModels();
        foreach (IModel model in table.Models.Objects) placed.Track(model);

        Assert.That(placed.WithUnits(table).Count(), Is.EqualTo(6));
    }

    // Leaving a game: the set empties, and a straggling creation or position event cannot refill it.
    [Test]
    public void AfterDetach_NothingIsTracked()
    {
        (GameDataStore store, TableState table, PlacedModels placed) = Client();
        placed.Detach();

        StoreReplay.Rebuild(store, HostCatchUp());

        Assert.That(placed.Count, Is.EqualTo(0));
        Assert.That(placed.WithUnits(table), Is.Empty);
    }
}
