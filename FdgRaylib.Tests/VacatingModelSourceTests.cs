using System;
using System.Collections.Generic;
using System.Linq;
using FDG;
using FDG.Data;
using FDG.StageResolution.Requests;
using FdgRaylib.Rendering.Resolvers;
using NUnit.Framework;

namespace FdgRaylib.Tests;

/// <summary>
/// #472 — a reposition placement (Teleport, Fanatic, reposition-at-activation) leaves every model's real
/// base where it stands until Done, so a solid old base under a neighbour's new cyan spot looked like one
/// model stacked on another. The renderer now draws a vacated base as a faint outline; these pin the seam
/// it asks (which models are leaving, and that only the pending resolver answers). The outline itself is
/// Raylib drawing and stays hand-verified.
/// </summary>
[TestFixture]
public class VacatingModelSourceTests
{
    private sealed class FakeResolver : IGuiResolver
    {
        public bool HasPendingRequest { get; set; }
        public void Draw(int screenW, int screenH) { }
    }

    private sealed class FakeVacatingSource : IGuiResolver, IVacatingModelSource
    {
        public bool HasPendingRequest { get; set; }
        public void Draw(int screenW, int screenH) { }
        public bool IsVacating(IModel model) => true;
    }

    private static (GuiPlaceObjectsResolver<ModelData> resolver, PlaceObjectsRequest<ModelData> request,
        List<ModelData> models, ModelData bystander) Pending(int count)
    {
        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        var bindings = new List<DataBinding<ModelData>>();
        var models = new List<ModelData>();
        for (int i = 0; i < count; i++)
        {
            var binding = store.GetDataBinding<ModelData>(store.Create(
                new ModelData(0.5f, new List<Weapon>(), new Position(10f + i * 1.2f, 10f), store)));
            bindings.Add(binding);
            models.Add(binding.GetValue());
        }
        ModelData bystander = store.GetDataBinding<ModelData>(store.Create(
            new ModelData(0.5f, new List<Weapon>(), new Position(30f, 30f), store))).GetValue();

        var resolver = new GuiPlaceObjectsResolver<ModelData>(new TableState(store), new FormationModeState());
        var request = new PlaceObjectsRequest<ModelData>(new PlayerID(Guid.NewGuid()), "Teleport",
            new RectangularZone(0f, 48f, 0f, 12f), bindings);
        _ = resolver.Resolve(request);
        return (resolver, request, models, bystander);
    }

    [Test]
    public void PlacementResolver_OffersItselfAsAVacatingSource()
    {
        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        Assert.That(new GuiPlaceObjectsResolver<ModelData>(new TableState(store), new FormationModeState()),
            Is.InstanceOf<IVacatingModelSource>());
    }

    [Test]
    public void BeforeAnythingIsPlaced_NoModelIsVacating()
    {
        // Until a model has a new spot its real base is the only one on screen and must stay solid.
        var (resolver, _, models, _) = Pending(3);

        Assert.That(models.Any(resolver.IsVacating), Is.False);
    }

    [Test]
    public void OncePlaced_EveryPlacedModelIsVacating_AndNoOtherModelIs()
    {
        var (resolver, request, models, bystander) = Pending(3);

        resolver.AutoPlace(request);

        Assert.That(resolver.Placed, Has.Count.EqualTo(3));
        Assert.That(models.All(resolver.IsVacating), Is.True,
            "each placed model's old base is the spot it is leaving");
        Assert.That(resolver.IsVacating(bystander), Is.False,
            "a model outside the placement keeps its solid base");
    }

    [Test]
    public void IdleResolver_ReportsNothingVacating()
    {
        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        var resolver = new GuiPlaceObjectsResolver<ModelData>(new TableState(store), new FormationModeState());
        ModelData model = store.GetDataBinding<ModelData>(store.Create(
            new ModelData(0.5f, new List<Weapon>(), new Position(5f, 5f), store))).GetValue();

        Assert.That(resolver.IsVacating(model), Is.False);
    }

    [Test]
    public void ActiveVacatingSource_IsThePendingResolver()
    {
        var overlay = new GuiResolverOverlay();
        var idle = new FakeVacatingSource { HasPendingRequest = false };
        var pending = new FakeVacatingSource { HasPendingRequest = true };
        overlay.Register(idle);
        overlay.Register(pending);

        Assert.That(overlay.ActiveVacatingSource, Is.SameAs(pending));
    }

    [Test]
    public void ActiveVacatingSource_IsNullWhenThePendingResolverDoesNotOptIn()
    {
        // A finished placement must not keep fading bases once a dice prompt or target pick is up.
        var overlay = new GuiResolverOverlay();
        overlay.Register(new FakeVacatingSource { HasPendingRequest = false });
        overlay.Register(new FakeResolver { HasPendingRequest = true });

        Assert.That(overlay.ActiveVacatingSource, Is.Null);
    }
}
