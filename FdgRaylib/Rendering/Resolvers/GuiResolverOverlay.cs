using FDG.StageResolution.Previews;
using FdgRaylib.Rendering.Previews;

namespace FdgRaylib.Rendering.Resolvers;

/// <summary>
/// Holds all GUI resolvers and draws whichever one is currently waiting for player input.
/// Call Draw() every frame from the game render loop.
/// </summary>
public class GuiResolverOverlay
{
    private readonly List<IGuiResolver> _resolvers = new();

    public void Register(IGuiResolver resolver) => _resolvers.Add(resolver);

    /// <summary>
    /// The #280 preview publisher and remote-preview drawer, built by <see cref="AttachPreviews"/>
    /// at launch. They ride the overlay for the same reason the settings above do: the overlay is
    /// what TransitionToGame already receives, and both need pieces (the game's preview channel /
    /// feed) that exist only once a game is launched. Null until then (and always in headless).
    /// </summary>
    public PreviewPublisher? PreviewPublisher { get; private set; }

    public RemotePreviewOverlay? RemotePreviews { get; private set; }

    /// <summary>
    /// Wires live decision-preview sharing (#280) for a launched game: a publisher that streams
    /// the active resolver's preview (when it opts into <see cref="IPreviewSource"/>) and a
    /// remote overlay that draws every other player's, with the movement family's ghost+path and
    /// the placement family's marker payloads registered. Called by GameGuiWiring right after the
    /// game's interfaces are assigned; the renderer picks both up at TransitionToGame.
    /// </summary>
    public void AttachPreviews(IPreviewChannel channel, IPreviewFeed feed, FDG.ITableState tableState)
    {
        var remote = new RemotePreviewOverlay(feed, tableState);
        remote.RegisterPayload<GhostPathBase>();
        remote.RegisterPayload<GhostPathGhosts>();
        remote.Register(new GhostPathPreviewPresenter());
        remote.RegisterPayload<ObjectiveMarkerPreview>();
        remote.RegisterPayload<TerrainFootprintPreview>();
        remote.Register(new MarkerPreviewPresenter());
        RemotePreviews = remote;

        PreviewPublisher = new PreviewPublisher(channel, () => ActivePreviewSource);
    }

    /// <summary>
    /// The currently active resolver's preview source (#280), if it opts in. Null when no resolver
    /// is pending or the active one shares no preview.
    /// </summary>
    public IPreviewSource? ActivePreviewSource
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r.HasPendingRequest)
                    return r as IPreviewSource;
            return null;
        }
    }

    /// <summary>
    /// The launched game's #201 cover-proximity-exceptions setting, stamped by
    /// <c>ResolverRegistryFactory.BuildGui</c>. Rides the overlay because the renderer receives it
    /// at TransitionToGame and hands it to the tactical overlay's rules probe - keeping every
    /// client-side cover preview on the same setting the host's CoverCheckStage rolls with.
    /// </summary>
    public bool CoverProximityExceptions { get; set; } = true;

    // #384: the launched game's see-through-allies LoS house rule (lobby toggle, default off =
    // official rules), stamped in BuildGui so previews match what the engine will rule.
    public bool SeeThroughFriendlyUnits { get; set; }

    /// <summary>
    /// The launched game's #265 table background (lobby setting, synced to every player, saved with
    /// the game), stamped by <c>ResolverRegistryFactory.BuildGui</c>. Rides the overlay for the same
    /// reason the cover setting above does: it is a per-launch setting the renderer needs, and the
    /// overlay is what TransitionToGame already receives. Nothing in the resolvers reads it.
    /// </summary>
    public FDG.ETableBackground TableBackground { get; set; } = FDG.ETableBackground.Forest;

    /// <summary>
    /// The movement resolver in this overlay, if one is registered (always, in a GUI build). The
    /// tactical overlay pulls the active move job off it and routes enemy pin-clicks back to it, so
    /// the renderer wires the two together once at game start.
    /// </summary>
    public GuiDefineMovementResolver? MovementResolver
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r is GuiDefineMovementResolver m) return m;
            return null;
        }
    }

    /// <summary>True while any resolver is waiting on the player — the resolver panel is showing a prompt.</summary>
    public bool HasAnyPending
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r.HasPendingRequest) return true;
            return false;
        }
    }

    public void UpdateLayout(float scale, int originX, int originY, float tableH)
    {
        foreach (IGuiResolver r in _resolvers)
            if (r is IGuiCanvasOverlay c) c.UpdateLayout(scale, originX, originY, tableH);
    }

    /// <summary>
    /// Returns the ICanvasInteractionHandler for the currently active resolver, if it
    /// implements one. Null when no resolver is pending or the active one doesn't opt in.
    /// </summary>
    public ICanvasInteractionHandler? ActiveInteractionHandler
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r.HasPendingRequest)
                    return r as ICanvasInteractionHandler;
            return null;
        }
    }

    /// <summary>
    /// #230: the currently active resolver's ghost positions, if it opts in — what the tactical overlay
    /// anchors its opportunity field on when no move job is running (placement). Null when no resolver is
    /// pending or the active one has no ghosts to offer.
    /// </summary>
    public IGhostFieldSource? ActiveGhostField
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r.HasPendingRequest)
                    return r as IGhostFieldSource;
            return null;
        }
    }

    /// <summary>
    /// #472: the currently active resolver's vacating models, if it opts in - the renderer draws their real
    /// bases as faint outlines while a reposition placement is pending. Null when no resolver is pending or
    /// the active one moves nothing.
    /// </summary>
    public IVacatingModelSource? ActiveVacatingSource
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r.HasPendingRequest)
                    return r as IVacatingModelSource;
            return null;
        }
    }

    /// <summary>
    /// The currently active resolver's enemy-exclusion zone (Ambush reserve placement), if it opts in.
    /// Null when no resolver is pending or the active one imposes no enemy-distance constraint.
    /// </summary>
    public IEnemyExclusionProvider? ActiveEnemyExclusion
    {
        get
        {
            foreach (IGuiResolver r in _resolvers)
                if (r.HasPendingRequest)
                    return r as IEnemyExclusionProvider;
            return null;
        }
    }

    public void Draw(int screenW, int screenH)
    {
        foreach (IGuiResolver r in _resolvers)
        {
            if (r.HasPendingRequest)
            {
                r.Draw(screenW, screenH);
                return; // only one at a time
            }
        }
    }
}
