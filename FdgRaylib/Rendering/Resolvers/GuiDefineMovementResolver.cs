using System.Numerics;
using FDG;
using FDG.Data;
using FDG.StageResolution;
using FDG.StageResolution.Requests;
using FDG.Stages;
using FDG.Utilities;
using FdgRaylib.Placement;
using FdgRaylib.Rendering.Previews;
using ImGuiNET;

namespace FdgRaylib.Rendering.Resolvers;

public class GuiDefineMovementResolver
    : IStageResolver<DefineMovementPathRequest, CancellableResult<List<ModelMoveEntry>>>, IGuiResolver, IGuiCanvasOverlay,
      IPreviewSource
{
    private readonly ITableState _tableState;
    private readonly FormationModeState _formationMode;
    private readonly object _lock = new();

    // Group-mode pending rotation (radians), applied about the formation centroid. Reset to 0 each
    // time a group step is committed (the rotation is baked into the new positions) and each Resolve.
    private float _groupRotation;
    // Group facing offset (radians) from the step's direction of travel (#150). Reset with _groupRotation on
    // each committed step (#409): the committed step keeps its own offset (#282), and carrying it into the
    // next step turned a unit the player had just wheeled to face its new front sideways again the moment it
    // moved off - for long bases, straight into each other.
    private float _groupFacingAngle;

    // The live pending position of every model in group mode (where the phantom currently sits), so the
    // targeting overlay can draw ghost-aware fire lines for the whole unit. Refreshed each frame the
    // group ghost is drawn; null otherwise.
    private Dictionary<IModel, Position>? _groupGhostPositions;
    // ...and the facing each phantom is drawn with (#409: per model when the unit moves rigidly).
    private Dictionary<IModel, Float2>? _groupGhostFacings;
    // #409 opt-in: group steps face the direction of travel and re-form to fit, instead of moving rigidly.
    // Kept across moves for the session, like the other panel toggles.
    private bool _reformToTurn;

    // Per-model manual rotation offset (radians) (#150): a model the player rotated by hand in single mode
    // faces its direction of travel rotated by this offset (not a fixed lock). Cleared each Resolve.
    private readonly Dictionary<IModel, float> _manualOffsets = new();

    // #277: the group-mode formation options for this request (index 0 = current shape, unchanged).
    // Built lazily on the first group frame; reset each Resolve, and back to "current" on each commit
    // (a committed step bakes the picked shape into the unit's real waypoints).
    private FormationCycle? _formationCycle;

    // Rotates an existing facing (unit normal) by `radians`, same matrix as the rigid position rotation.
    private static Float2 RotateFloat2(Float2 f, float radians)
    {
        float cos = MathF.Cos(radians), sin = MathF.Sin(radians);
        return new Float2(f.X * cos - f.Y * sin, f.X * sin + f.Y * cos);
    }

    // Facing from a segment's direction of travel (#150); falls back for a zero-length segment.
    private static Float2 TravelFacing(Position from, Position to, Float2 fallback)
    {
        float dx = to.x - from.x, dz = to.z - from.z;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        return len > 1e-4f ? new Float2(dx / len, dz / len) : fallback;
    }

    // Two attitudes that are the same heading - the common case, where #341's two-attitude clamp collapses
    // back to one pass. Mirrors MovementUtilities.FacingsEqual (engine side).
    private static bool FacingsEqual(Float2 a, Float2 b)
        => MathF.Abs(a.X - b.X) < 1e-4f && MathF.Abs(a.Y - b.Y) < 1e-4f;

    // #312: where a model's ghost STANDS while planning -- the last committed waypoint at the facing it
    // was placed with (#282), or the resting base for a model with no waypoints yet. This single
    // definition feeds BOTH the final-ghost draw and the hover/click hit test, so the visible ghost and
    // the click hotspot cannot drift apart.
    private static (IModel model, Position at, Float2 facing) PlannedPose(PathTemplate pt, IModel model,
        IReadOnlyList<Position> pathPoints)
    {
        if (pathPoints.Count == 0) return (model, model.Position, model.Facing);

        Position last = pathPoints[^1];
        Position beforeLast = pathPoints.Count >= 2 ? pathPoints[^2] : model.Position;
        IReadOnlyList<float> storedOffsets = pt.GetModelFacingOffsets(model);
        float finalOffset = storedOffsets.Count > 0 ? storedOffsets[^1] : 0f;
        return (model, last, RotateFloat2(TravelFacing(beforeLast, last, model.Facing), finalOffset));
    }

    // Layout — main-thread only
    private float _scale  = 10f;
    private float _tableH = GameWideConstants.DEFAULT_TABLE_HEIGHT_INCHES;
    private int   _originX, _originY;

    // Request state
    private DefineMovementPathRequest? _request;
    private TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>>? _tcs;

    // Pathing state — main-thread only after Resolve assigns it
    private PathTemplate? _pathTemplate;
    private IModel? _selectedModel;

    // #326: the roster row the pointer was over at the END of the previous frame. The panel is drawn after
    // the table, so the roster -> table direction of the two-way hover binding (#286) needs the same
    // single-frame handshake GuiAssignWoundsResolver uses for the opposite direction: record it in
    // DrawInfoPanel, consume it at the top of the next Draw, clear it there so the highlight dies the
    // instant the cursor leaves the row. Kept OUT of the click hit test on purpose - it is a highlight
    // source only, and a frame-old value must never decide which model a click on the table selects.
    private IModel? _panelHoveredModel;
    private bool _stayInAdvance; // toggle — off by default, reset each Resolve
    private bool _stayInRush;    // #468: same, clamping to Rush (keeps a move out of the charge-only band)
    /// <summary>#333: the "models still on the start line" confirmation is up. While it is, it owns the
    /// keyboard and the table — otherwise the same Enter press would answer the popup and re-press Done
    /// behind it, and a stray click would drop a waypoint the player never saw them place.</summary>
    private bool _donePopupOpen;
    private const string DonePopupTitle = "Finish the move?";

    // Named so the width the popup reserves and the text it draws are measured from the same strings.
    private const string FinishMoveLabel = "Finish the move";
    private const string KeepMovingLabel = "Keep moving";
    private bool _showTargeting = true; // toggle — on by default, persists across Resolve calls (covers both ranged + melee)

    // #162 tactical overlay hook: hover-anchored fields, band snap, pips. Null in headless / before
    // wiring; every call is null-guarded. (#312: the click-to-pin gesture is gone — a left-click on an
    // enemy base no longer does anything overlay-side, so it can never eat a waypoint placement.)
    private TacticalOverlay.TacticalOverlayController? _tactical;
    public void SetTacticalOverlay(TacticalOverlay.TacticalOverlayController? tactical) => _tactical = tactical;

    // #162: per-frame planned positions of the moving unit's models, read by the tactical overlay for its
    // pips / eligible-counts / distance readout. Committed = each model's last waypoint (or start);
    // Ghost = committed but with the live mouse ghost for the selected model (single) / phantoms (group).
    private readonly Dictionary<IModel, Position> _committedSnapshot = new();
    private readonly Dictionary<IModel, Position> _ghostSnapshot = new();
    public IReadOnlyDictionary<IModel, Position> CommittedPositions => _committedSnapshot;
    public IReadOnlyDictionary<IModel, Position> GhostPositions => _ghostSnapshot;

    // #280: the request the snapshots above were last written for - main-thread only, written at
    // the end of Draw. BuildPreviewState trusts the ghost snapshot only when this matches the
    // pending request, so a fresh request never streams the previous move's ghosts.
    private DefineMovementPathRequest? _snapshotRequest;

    private static int BandCode(MoveBand band) => band switch
    {
        MoveBand.Advance => GhostPathBands.Advance,
        MoveBand.Rush    => GhostPathBands.Rush,
        _                => GhostPathBands.Charge,
    };

    /// <summary>
    /// #280: the move being planned, as the shared ghost+path vocabulary - committed waypoints per
    /// model in the "base" slot (click cadence), live ghost positions in the "ghost" slot (~10 Hz,
    /// only models whose ghost left their committed endpoint). Called by the preview publisher on
    /// the main thread after Draw, so the ghost snapshot is this frame's.
    /// </summary>
    public PreviewState? BuildPreviewState()
    {
        DefineMovementPathRequest? request;
        PathTemplate? pt;
        lock (_lock) { request = _request; pt = _pathTemplate; }
        if (request == null || pt == null) return null;

        bool group = _formationMode.IsGroup;
        bool ghostSnapshotValid = ReferenceEquals(_snapshotRequest, request);
        var paths = pt.CurrentPaths; // allocates per access - hold it

        var baseModels = new List<GhostPathBaseModel>(paths.Count);
        var ghosts = new List<GhostPathGhost>();
        int contentHash = 17;
        int index = 0;

        foreach (var kvp in paths)
        {
            IModel m = kvp.Key;
            IReadOnlyList<Position> waypoints = kvp.Value;
            // #282: the live offset only shapes the mouse ghost; the committed endpoint keeps the offset
            // its waypoint was placed with (same derivation as the local final ghost).
            float liveOffset = group ? _groupFacingAngle : _manualOffsets.GetValueOrDefault(m);

            var points = new List<GhostPathPoint>(waypoints.Count);
            foreach (Position p in waypoints)
                points.Add(new GhostPathPoint(PreviewQuantize.Inches(p.x), PreviewQuantize.Inches(p.z)));

            // Facing at the committed endpoint - literally the same derivation as the local final ghost and
            // the click hit test (#150/#312), so a remote viewer's ghost cannot drift from the placer's.
            Float2 finalFacing = PlannedPose(pt, m, waypoints).facing;

            var (mAdvance, mRush, mCharge) = request.BudgetFor(m.ID);
            bool hasChargeBand = mCharge > mRush + 0.0001f;
            float committedDist = pt.GetTotalDistanceMoved(m);

            baseModels.Add(new GhostPathBaseModel(m.ID.ID, points,
                PreviewQuantize.Inches(finalFacing.X), PreviewQuantize.Inches(finalFacing.Y),
                BandCode(ClassifyBand(committedDist, mAdvance, mRush, hasChargeBand))));

            unchecked
            {
                contentHash = contentHash * 31 + m.ID.ID.GetHashCode();
                foreach (GhostPathPoint p in points)
                {
                    contentHash = contentHash * 31 + p.X.GetHashCode();
                    contentHash = contentHash * 31 + p.Z.GetHashCode();
                }
            }

            // Live ghost, omitted when it sits on the committed endpoint (carries no information -
            // in single mode that reduces the stream to just the selected model).
            Position committed = pt.GetModelLastPathPosition(m);
            if (ghostSnapshotValid && _ghostSnapshot.TryGetValue(m, out Position ghost))
            {
                float ghostDist = Position.GetDistance2D(committed, ghost);
                if (ghostDist > PreviewQuantize.GhostEpsilonInches)
                {
                    Float2 ghostFacing = group && _groupGhostFacings?.TryGetValue(m, out Float2 gf) == true
                        ? gf : RotateFloat2(TravelFacing(committed, ghost, m.Facing), liveOffset);
                    int band = BandCode(ClassifyBand(committedDist + ghostDist, mAdvance, mRush, hasChargeBand));
                    ghosts.Add(new GhostPathGhost(index, PreviewQuantize.Inches(ghost.x), PreviewQuantize.Inches(ghost.z),
                        PreviewQuantize.Inches(ghostFacing.X), PreviewQuantize.Inches(ghostFacing.Y), band));
                }
            }
            index++;
        }

        return new PreviewState(request.TargetPlayerID, new List<PreviewSlotPayload>
        {
            new PreviewSlotPayload(GhostPathSlots.Base, new GhostPathBase(contentHash, baseModels)),
            new PreviewSlotPayload(GhostPathSlots.Ghost, new GhostPathGhosts(contentHash, ghosts)),
        });
    }

    // #155: per-frame difficult-terrain warning state, set where the ghost/phantoms clamp and read by the
    // info panel. Crossing = a model moves through difficult terrain (total move held to 6"); stopped = a
    // model couldn't afford to enter, so it was held at the terrain edge. Reset at the top of each Draw.
    private bool _frameDifficultCrossing;
    private bool _frameDifficultStopped;
    // #317: impassible terrain flags every phantom of a blocked group step, so its label draws once per frame.
    private bool _frameImpassibleLabelDrawn;
    // #409: the formation a group step re-forms into this frame (null = a plain rigid step), for the panel.
    private string? _frameReformName;

    // #334: per-frame forced-charge state, all of it rebuilt at the top of Draw and read by the canvas passes
    // and the info panel. A move may legally END inside the 1" standoff band - the movement validator lets it
    // through on purpose (#206) - but the unit then cannot Pass at Choose Action, so it must Charge. That
    // consequence was invisible until after the move was committed.
    private readonly List<ForcedChargeUtilities.StandoffPose> _frameEnemyPoses = new();
    private readonly List<IUnit> _frameEnemyUnits = new();       // parallel to _frameEnemyPoses
    private readonly List<int> _frameBandEnemies = new();        // reachable subset: which bands to draw
    private readonly HashSet<int> _frameContactedEnemies = new();
    private readonly List<(Position from, Position to)> _frameForcedLinks = new();
    private readonly List<string> _frameForcedUnitNames = new();
    private int _frameForcedMoverCount;

    // Move bands: Advance (green, can shoot after), Rush (yellow, can't shoot), Charge (orange,
    // only legal if at least one model ends in melee). The Charge band only exists for units
    // whose Charge distance is greater than their Rush distance — when equal, there are only
    // two bands and the visual matches the pre-decoupling behavior.
    private enum MoveBand { Advance, Rush, Charge }

    private static readonly uint AdvanceColor    = MoveBandColors.AdvanceAt(0.95f); // shared with #471 placement
    private static readonly uint RushColor       = MoveBandColors.RushAt(0.95f);
    private static readonly uint ChargeColor     = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.55f, 0.10f, 0.95f));
    private static readonly uint AdvanceRingCol  = ImGui.ColorConvertFloat4ToU32(new Vector4(0.25f, 0.95f, 0.25f, 0.55f));
    private static readonly uint RushRingCol     = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.92f, 0.20f, 0.55f));
    private static readonly uint ChargeRingCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.55f, 0.10f, 0.55f));
    private static readonly uint AdvanceFill     = MoveBandColors.AdvanceAt(0.40f);
    private static readonly uint RushFill        = MoveBandColors.RushAt(0.40f);
    private static readonly uint ChargeFill      = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.55f, 0.10f, 0.40f));
    private static readonly uint SelectionOutline = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.95f));
    private static readonly uint ModelOutline    = ImGui.ColorConvertFloat4ToU32(new Vector4(0.7f, 0.7f, 0.7f, 0.7f));
    // #295: hover on an unselected model in single mode -- deliberately a dimmer, filled version of the
    // white selection outline rather than a new hue, so it reads as "this is about to BE the selection"
    // and can't be mistaken for a move band (green/yellow/orange) or an illegal placement (red).
    private static readonly uint HoverOutline    = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.75f));
    private static readonly uint HoverFill       = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.18f));

    // #326 roster. The two distance colours are the same green / orange the selected-model line has always
    // used for "advance - may shoot" / "RUSH - cannot shoot", now carried per row so the whole unit's
    // shooting status is legible at a glance. The row highlight matches GuiAssignWoundsResolver's, since it
    // means the same thing there: this is the model the pointer is on out on the table.
    private static readonly Vector4 AdvanceTextCol   = new(0.25f, 0.95f, 0.25f, 1f);
    private static readonly Vector4 RushTextCol      = new(1.00f, 0.55f, 0.10f, 1f);
    private static readonly uint RosterHighlightBg   = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.10f));
    private static readonly uint RosterHighlightLine = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.75f));
    private static readonly uint GhostOutline    = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.85f));
    private static readonly uint FinalGhostCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.25f));
    private static readonly uint CohesionLineCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.55f, 0.55f, 0.90f));
    private static readonly uint OverlapFill     = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.25f, 0.25f, 0.55f));
    private static readonly uint ChargeTextCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.92f, 0.30f, 1f));
    /// <summary>
    /// #480 (OPR 3.6.1 "charges the closest valid target"): the per-enemy "N can charge" line, with " - closest" when a
    /// charge at that enemy would be at the closest valid target (the engine's mark on the move request, for a mover whose
    /// rules read it - never re-measured here).
    /// </summary>
    internal static string ChargeCountLabel(DefineMovementPathRequest request, IUnit enemy, int chargers) =>
        request.ClosestChargeTargets != null && request.ClosestChargeTargets.Contains(enemy.ID)
            ? $"{chargers} can charge - closest"
            : $"{chargers} can charge";

    private static readonly uint ChargeLineCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.85f, 0.20f, 0.95f));
    private static readonly uint DangerBadgeFill    = ImGui.ColorConvertFloat4ToU32(new Vector4(0.85f, 0.15f, 0.15f, 0.90f));
    private static readonly uint DangerBadgeOutline = ImGui.ColorConvertFloat4ToU32(new Vector4(0.30f, 0.02f, 0.02f, 1f));
    private static readonly uint DangerBadgeTextCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 1f));
    // #155: a path that crosses Dangerous terrain draws solid red (overriding its band colour); one that
    // crosses Difficult terrain draws dotted gray. Dangerous wins when a path crosses both.
    private static readonly uint DangerPathCol    = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.20f, 0.20f, 0.95f));
    private static readonly uint DifficultPathCol = ImGui.ColorConvertFloat4ToU32(new Vector4(0.62f, 0.62f, 0.62f, 0.95f));
    // #317: the difficult-terrain shortfall phantom - where the move WOULD have reached but for the clamp.
    // Deliberately the palest thing on the table (and no band hue), so it reads as "not where you're going";
    // the dotted link continues the same gray the difficult-crossing path lines already use.
    private static readonly uint ShortfallFill    = ImGui.ColorConvertFloat4ToU32(new Vector4(0.78f, 0.78f, 0.80f, 0.16f));
    private static readonly uint ShortfallOutline = ImGui.ColorConvertFloat4ToU32(new Vector4(0.78f, 0.78f, 0.80f, 0.55f));
    private static readonly uint ShortfallTextCol = ImGui.ColorConvertFloat4ToU32(new Vector4(0.80f, 0.80f, 0.83f, 1f));
    // "Show me why" for an impassible-flagged path: the offending piece gets a red wash + outline and the
    // model's oriented footprint is drawn at the point of first contact. The collision is often NOT under
    // the node being placed - an earlier leg can be the one that collides - so the plain red flag read as
    // "can't place here though nothing is between the last point and this one".
    // #341: the contact may now also be a NODE POSE rather than a leg (a rotation the base has room to
    // travel with but not to stand in), which draws as the oriented footprint at that node with no line -
    // the collision is the attitude, not the ground crossed to reach it.
    private static readonly uint CrossingZoneFill      = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.25f, 0.25f, 0.22f));
    private static readonly uint CrossingZoneOutline   = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.30f, 0.30f, 0.95f));
    private static readonly uint CrossingFootprintFill = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.25f, 0.25f, 0.18f));
    // #317: the impassible label takes the red of the wash it explains, lightened to stay readable as text -
    // deliberately NOT the shortfall gray, since this move is refused rather than merely shortened.
    private static readonly uint ImpassibleTextCol     = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.50f, 0.47f, 1f));
    // #334: the 1" forced-charge standoff band. A DARK / burnt orange (owner's call, 2026-08-04 GUI verify -
    // the first pass was magenta and read too soft for a boundary this consequential).
    //
    // Note what this hue is deliberately living next to: bright orange (1.00, 0.55, 0.10) is already the
    // CHARGE DISTANCE band and the Rush label - a budget, not an obligation, and confusing the two is exactly
    // the risk this item exists to remove. These separate from it by VALUE, not hue: distinctly deeper and
    // browner, and they hug enemy bases while the charge rings are big circles centred on the mover, so the
    // two never draw the same shape in the same place. If either palette is ever retuned, retune both.
    // Faint = "this is where the obligation starts"; bright = "your move ends in it".
    private static readonly uint StandoffBandCol       = ImGui.ColorConvertFloat4ToU32(new Vector4(0.85f, 0.33f, 0.02f, 0.60f));
    private static readonly uint StandoffBandHotCol    = ImGui.ColorConvertFloat4ToU32(new Vector4(0.90f, 0.35f, 0.03f, 1.00f));
    private static readonly uint StandoffLinkCol       = ImGui.ColorConvertFloat4ToU32(new Vector4(0.90f, 0.35f, 0.03f, 0.95f));
    private static readonly uint StandoffGhostFill     = ImGui.ColorConvertFloat4ToU32(new Vector4(0.88f, 0.34f, 0.03f, 0.50f));
    // Lifted off the band colour so it stays legible on the dark panel, and kept deeper than RushTextCol
    // (1.00, 0.55, 0.10) so the warning never reads as another Rush line.
    private static readonly Vector4 StandoffTextCol    = new(0.98f, 0.42f, 0.10f, 1f);
    // Solid enough to read as a drawn boundary rather than a wash, at both weights.
    private const float StandoffBandThickness    = 2.0f;
    private const float StandoffBandHotThickness = 3.5f;

    public GuiDefineMovementResolver(ITableState tableState, FormationModeState formationMode,
        bool coverProximityExceptions = true, bool seeThroughFriendlyUnits = false)
    {
        _tableState = tableState;
        _formationMode = formationMode;
        _coverProximityExceptions = coverProximityExceptions;
        _seeThroughFriendlyUnits = seeThroughFriendlyUnits;
    }

    // #201: the launched game's cover-proximity-exceptions setting, so the aim-line preview's
    // cover verdict (dashed line / cover tag) matches what CoverCheckStage will actually roll.
    private readonly bool _coverProximityExceptions;

    // #384: the launched game's see-through-allies LoS house rule, so the fire-line preview's
    // blockers match what the shoot stage will rule after this move.
    private readonly bool _seeThroughFriendlyUnits;

    public void UpdateLayout(float scale, int originX, int originY, float tableH)
    {
        _scale   = scale;
        _originX = originX;
        _originY = originY;
        _tableH  = tableH;
    }

    public bool HasPendingRequest { get { lock (_lock) return _request != null; } }

    /// <summary>
    /// The move job currently being resolved, or null when idle. Read by the tactical overlay on the
    /// main thread (pull model) to auto-show threat frontiers, pick the reference player/radius, and
    /// scope pins to the job. Lock-guarded like <see cref="HasPendingRequest"/> since Resolve runs on
    /// the engine thread.
    /// </summary>
    public DefineMovementPathRequest? ActiveRequest { get { lock (_lock) return _request; } }

    public Task<CancellableResult<List<ModelMoveEntry>>> Resolve(DefineMovementPathRequest request)
    {
        var tcs = new TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>>();
        var template = new PathTemplate(request.UnitDataBinding, request.MaxAdvanceDistance, request.MaxDistanceInches);
        var first = request.UnitDataBinding.GetValue().ModelBindings
            .Select(mb => mb.GetValue() as IModel)
            .FirstOrDefault(m => m != null && m.GetIsAlive());

        lock (_lock)
        {
            _tcs           = tcs;
            _request       = request;
            _pathTemplate  = template;
            _selectedModel = first;
            _stayInAdvance = false;
            _stayInRush = false;
            _groupRotation = 0f;
            _groupFacingAngle = 0f;
            _groupGhostPositions = null;
            _groupGhostFacings = null;
            _manualOffsets.Clear();
            _formationCycle = null;
            _reformCache = null;
            _reformHeldTravel = null;
            _reformPreferred = null;
            _panelHoveredModel = null;
            _donePopupOpen = false;
        }
        return tcs.Task;
    }

    public void Draw(int screenW, int screenH)
    {
        DefineMovementPathRequest? request;
        TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>>? tcs;
        PathTemplate? pt;
        lock (_lock) { request = _request; tcs = _tcs; pt = _pathTemplate; }
        if (request == null || tcs == null || pt == null) return;

        var io       = ImGui.GetIO();
        var dl       = ImGui.GetBackgroundDrawList();
        var terrain  = _tableState.Terrain.Objects.ToList();
        var paths    = pt.CurrentPaths;

        // Shared pointer/keyboard state and the current placement mode. Resolved before anything is
        // drawn so the hover highlight below and the click handler at the end of Draw agree.
        bool overTable = IsOverTable(io.MousePos.X, io.MousePos.Y);
        // #333: the Done confirmation owns both input channels while it is up. Folded into wantInput here
        // rather than checked at each key, so Backspace/R/Tab/G are muted by construction; the modal's own
        // WantCaptureMouse would cover the clicks, but the table gate below says so explicitly too.
        bool wantInput = !io.WantCaptureMouse && !io.WantCaptureKeyboard && !_donePopupOpen;
        bool advanceOnly = _stayInAdvance || ImGui.IsKeyDown(ImGuiKey.LeftShift) || ImGui.IsKeyDown(ImGuiKey.RightShift);
        // #468: the Rush counterpart - checkbox, or hold Ctrl. (Ctrl+Wheel still cycles the formation; the
        // clamp simply applies while the key is down.)
        bool rushOnly = _stayInRush || ImGui.IsKeyDown(ImGuiKey.LeftCtrl) || ImGui.IsKeyDown(ImGuiKey.RightCtrl);
        bool group = _formationMode.IsGroup;

        // #295: in single mode, clicking a model on the table also switches to it. Hit-test the pointer once
        // here so the same answer both paints the hover highlight and drives the click -- a highlight that
        // could disagree with what the click selects is worse than no highlight. Group mode has no per-model
        // selection, so nothing is hoverable there.
        // #312: hit-test each model at its PLANNED pose (final ghost position + facing), so a click on a
        // vacated start slot places a waypoint there instead of silently re-selecting the model that left.
        IModel? hoveredModel = null;
        if (!group && overTable && !io.WantCaptureMouse)
        {
            var (hx, hz) = PixelToInches(io.MousePos.X, io.MousePos.Y);
            hoveredModel = ModelPicker.HitTest(paths.Select(kvp => PlannedPose(pt, kvp.Key, kvp.Value)), hx, hz);
        }

        // #326: what gets the hover WASH is the table hit test or, failing that, last frame's hovered roster
        // row -- so running the cursor down the panel's list lights each model up on the table. What a CLICK
        // reads stays `hoveredModel` alone: the roster value is a frame old and the pointer is over the panel
        // when it is set, so letting it reach the click handler could select a model the player never aimed at.
        IModel? highlightModel = hoveredModel ?? (group ? null : _panelHoveredModel);
        _panelHoveredModel = null;

        // #155: per-frame terrain-consequence state. Difficult is ENFORCED (the ghost clamps so the
        // preview can never propose a move the validator's 6" cap would reject); Dangerous is ADVISORY
        // (badge + panel line - the roll is a gamble the player may take deliberately). Flying
        // (IgnoresImpassibleTerrain = the AllTerrain scope) waives Dangerous rolls entirely;
        // Strider/Flying (IgnoresDifficultTerrain) waive the difficult cap.
        bool difficultActive = !request.IgnoresDifficultTerrain
            && terrain.Any(t => t.TerrainType.HasFlag(ETerrainType.Difficult));
        bool dangerousActive = !request.IgnoresImpassibleTerrain
            && terrain.Any(t => t.TerrainType.HasFlag(ETerrainType.Dangerous));
        _frameDifficultCrossing = false;
        _frameDifficultStopped = false;
        _frameImpassibleLabelDrawn = false;
        _frameReformName = null;
        Dictionary<IModel, DataBinding<ModelData>> bindings = BuildBindingMap(request);
        var committedCrossedDifficult = new HashSet<IModel>();
        var committedCrossedDangerous = new HashSet<IModel>();
        foreach (var kvp in paths)
        {
            if (kvp.Value.Count == 0 || !bindings.TryGetValue(kvp.Key, out var binding)) continue;
            var entry = new ModelMoveEntry(binding, kvp.Value.ToList());
            if (difficultActive && MovementUtilities.DoesPathCrossDifficultTerrain(entry, terrain))
                committedCrossedDifficult.Add(kvp.Key);
            if (dangerousActive && MovementUtilities.DoesPathCrossDangerousTerrain(entry, terrain))
                committedCrossedDangerous.Add(kvp.Key);
        }

        float maxAdvance = request.MaxAdvanceDistance;
        float maxRush    = request.MaxRushDistance;
        float maxCharge  = request.MaxDistanceInches;
        // #093: single mode operates on the selected model, so the ghost/clamp/range-rings/bands use ITS own
        // budget — a joined hero with Fast shows bigger rings and can be placed further than its unitmates.
        // Group mode keeps the unit scalars here and applies each model's own budget in DrawGroupGhostAndInput.
        if (!group && _selectedModel != null)
            (maxAdvance, maxRush, maxCharge) = request.BudgetFor(_selectedModel.ID);
        bool  hasChargeBand = maxCharge > maxRush + 0.0001f;

        // #334: the forced-charge bands go down FIRST, under the paths and ghosts - they mark ground, and a
        // player aiming a waypoint must be able to see the boundary through whatever is drawn over it.
        RebuildStandoffBands(request, pt, paths);
        DrawStandoffBands(dl);

        // 1) Draw each model's start circle + committed path lines + final ghost circle
        foreach (var kvp in paths)
        {
            var model = kvp.Key;
            var pathPoints = kvp.Value;
            var start = model.Position;
            var (sx, sy) = InchesToPixel(start.x, start.z);

            // Start base outline (real model position) — drawn as the model's true shape (#149)
            bool isSelected = ReferenceEquals(model, _selectedModel);
            bool isHovered  = !isSelected && ReferenceEquals(model, highlightModel);
            uint outline = isSelected ? SelectionOutline : isHovered ? HoverOutline : ModelOutline;
            float thick  = isSelected || isHovered ? 2.5f : 1.5f;
            // #250: pass the facing — without it a rotated rectangular base drew axis-aligned and
            // mismatched the model rendered underneath it.
            // #295: the hovered model also gets a wash, so "click me to switch" is legible at a glance
            // even where a pale outline sits over a bright model sprite.
            if (isHovered)
                ModelBaseRenderer.DrawFilledImGui(dl, model.BaseShape, new Vector2(sx, sy), _scale, HoverFill,
                    outline, thick, model.Facing);
            else
                ModelBaseRenderer.DrawOutlineImGui(dl, model.BaseShape, new Vector2(sx, sy), _scale, outline, thick,
                    facing: model.Facing);

            // Path lines. #155: a model whose committed path crosses Dangerous terrain draws its whole path
            // solid red; crossing Difficult draws dotted gray; otherwise the per-segment band colour.
            if (pathPoints.Count > 0)
            {
                bool danger = committedCrossedDangerous.Contains(model);
                bool diff   = !danger && committedCrossedDifficult.Contains(model);
                Position prev = start;
                float cum = 0f;
                for (int i = 0; i < pathPoints.Count; i++)
                {
                    var cur = pathPoints[i];
                    var (px, py) = InchesToPixel(prev.x, prev.z);
                    var (cx, cy) = InchesToPixel(cur.x, cur.z);
                    var a = new Vector2(px, py); var b = new Vector2(cx, cy);
                    if      (danger) dl.AddLine(a, b, DangerPathCol, 2.5f);
                    else if (diff)   AddDottedLine(dl, a, b, DifficultPathCol, 2.5f);
                    else             dl.AddLine(a, b, LineColorFor(ClassifyBand(cum, maxAdvance, maxRush, hasChargeBand)), 2f);
                    cum += Position.GetDistance3D(prev, cur);
                    prev = cur;
                }

                // Final position ghost (true shape) + heading (#150): the direction of travel into the last
                // committed waypoint, rotated by the offset that waypoint was PLACED with (#282) - the live
                // rotation only shapes the mouse ghost, never the committed path. PlannedPose is the same
                // math the hover/click hit test uses (#312), so the drawn ghost IS the click hotspot.
                var (_, last, finalFacing) = PlannedPose(pt, model, pathPoints);
                var (lx, ly) = InchesToPixel(last.x, last.z);
                ModelBaseRenderer.DrawFilledImGui(dl, model.BaseShape, new Vector2(lx, ly), _scale, FinalGhostCol, outline, thick, finalFacing);
                ModelBaseRenderer.DrawHeadingImGui(dl, model.BaseShape, new Vector2(lx, ly), _scale, finalFacing, outline);
            }
        }

        Position? ghostPos = null;
        bool ghostOverlaps = false;
        float ghostExtraDist = 0f;

        // 2) Range rings around selected model's last waypoint (single mode only)
        if (!group && _selectedModel != null)
        {
            // #155: once the committed path has crossed difficult terrain, the 6" total cap governs
            // every band - shrink the rings so they show the model's true remaining reach.
            float ringAdvance = maxAdvance, ringRush = maxRush, ringCharge = maxCharge;
            if (difficultActive && committedCrossedDifficult.Contains(_selectedModel))
            {
                float cap = GameWideConstants.DIFFICULT_TERRAIN_MOVE_CAP_INCHES;
                ringAdvance = MathF.Min(ringAdvance, cap);
                ringRush    = MathF.Min(ringRush, cap);
                ringCharge  = MathF.Min(ringCharge, cap);
            }
            DrawRangeRings(dl, pt, ringAdvance, ringRush, ringCharge, ringCharge > ringRush + 0.0001f);
        }

        // 3) Ghost following mouse for selected model (clamped)
        if (!group && _selectedModel != null && overTable && !io.WantCaptureMouse)
        {
            var anchor = pt.GetModelLastPathPosition(_selectedModel);
            // #341: the attitude the model is STANDING at - what it departs this leg with. The live rotation
            // belongs to the node being placed; the clamps below must not apply it to the ground under the
            // anchor, or a model beside a wall or an enemy base can't be turned at all.
            Float2 anchorFacing = PlannedPose(pt, _selectedModel,
                paths.TryGetValue(_selectedModel, out var anchorPath)
                    ? anchorPath : (IReadOnlyList<Position>)System.Array.Empty<Position>()).facing;
            float totalSoFar = pt.GetTotalDistanceMoved(_selectedModel);
            float cap        = ChargeBandGate.MoveCap(advanceOnly, rushOnly, maxAdvance, maxRush, maxCharge);
            float remaining  = cap - totalSoFar;
            var (mx, mz) = PixelToInches(io.MousePos.X, io.MousePos.Y);
            // #162: magnetic snap to a focused-pin band boundary / threat frontier (Alt disables). Snapping
            // the input point here routes the result through the difficult/enemy/budget/overlap clamps below,
            // so it can never propose an illegal move.
            if (_tactical != null)
            {
                var snapped = _tactical.SnapInputPoint(new Float2(mx, mz));
                mx = snapped.X;
                mz = snapped.Y;
            }
            float dx = mx - anchor.x;
            float dz = mz - anchor.z;
            float dist = MathF.Sqrt(dx * dx + dz * dz);

            float allowed;
            if (remaining <= 0.001f)
            {
                allowed = 0f;
            }
            else if (dist <= remaining)
            {
                allowed = dist;
            }
            else
            {
                allowed = MathF.Max(0f, remaining - 0.001f); // small margin against float drift
            }

            // Ghost heading (#150): the travel direction toward the mouse (stable regardless of clamp
            // distance), rotated by any hand offset. Drives the ghost footprint AND both terrain/enemy clamps
            // so the clamps measure the same oriented base the ghost draws.
            Float2 ghostFacing = RotateFloat2(TravelFacing(anchor, new Position(mx, mz), _selectedModel.Facing),
                _manualOffsets.GetValueOrDefault(_selectedModel));

            // #155: difficult terrain enforces its own cap on top of the band cap. Crossing difficult
            // caps this model's TOTAL move at 6"; when entry is no longer affordable the ghost stops
            // just short of the terrain edge - the preview can never propose an invalid move.
            // #317: keep the pre-clamp travel so the shortfall can be drawn below - the ghost snapping back
            // with no visible cause was the thing playtesters couldn't read.
            float allowedIgnoringDifficult = allowed;
            var difficultClampKind = MovementUtilities.EDifficultClampKind.NotLimited;
            if (difficultActive && allowed > 0.0001f && dist > 0.0001f)
            {
                var segStart = new Float2(anchor.x, anchor.z);
                var segEnd   = new Float2(anchor.x + dx / dist * allowed, anchor.z + dz / dist * allowed);
                var clamp = MovementUtilities.ClampTravelForDifficultTerrainDetailed(segStart, segEnd, totalSoFar,
                    committedCrossedDifficult.Contains(_selectedModel), _selectedModel.BaseShape,
                    ghostFacing, terrain, request.IgnoresDifficultTerrain);
                allowed = clamp.AllowedInches;
                difficultClampKind = clamp.Kind;
                if (clamp.Kind == MovementUtilities.EDifficultClampKind.CappedCrossing) _frameDifficultCrossing = true;
                else if (clamp.Kind == MovementUtilities.EDifficultClampKind.StoppedShortOfEdge) _frameDifficultStopped = true;
            }

            // #155: other units' bases block the slide - stop the ghost just short of first contact so the
            // preview can't draw a move that passes through another model. Fly-over units (Strafing) skip it.
            if (allowed > 0.0001f && dist > 0.0001f && !request.CanMoveThroughEnemies)
                allowed = EnemyClampTravel(anchor, dx / dist, dz / dist, allowed, _selectedModel,
                    anchorFacing, ghostFacing, request);

            // #291: and the table edge stops it too - the model's whole BASE has to stay on the board, which
            // for a vehicle bites long before its centre reaches the edge. Clamped here (not just rejected at
            // Done) so the preview can never propose a move the engine validator would throw on.
            if (allowed > 0.0001f && dist > 0.0001f)
                allowed = MovementUtilities.ClampTravelToTable(anchor, dx / dist, dz / dist, allowed,
                    _selectedModel.BaseShape, ghostFacing);

            // #317: run the pre-clamp travel through the SAME enemy + table clamps, so the gray phantom shows
            // where this move would really have landed but for the terrain - not a point past an enemy base or
            // half off the board, which would blame difficult terrain for a limit it didn't impose.
            if (difficultClampKind != MovementUtilities.EDifficultClampKind.NotLimited && dist > 0.0001f)
            {
                if (allowedIgnoringDifficult > 0.0001f && !request.CanMoveThroughEnemies)
                    allowedIgnoringDifficult = EnemyClampTravel(anchor, dx / dist, dz / dist,
                        allowedIgnoringDifficult, _selectedModel, anchorFacing, ghostFacing, request);
                if (allowedIgnoringDifficult > 0.0001f)
                    allowedIgnoringDifficult = MovementUtilities.ClampTravelToTable(anchor, dx / dist, dz / dist,
                        allowedIgnoringDifficult, _selectedModel.BaseShape, ghostFacing);
            }

            float nx, nz;
            if (dist < 0.0001f) { nx = anchor.x; nz = anchor.z; }
            else                { nx = anchor.x + dx / dist * allowed; nz = anchor.z + dz / dist * allowed; }
            ghostPos = new Position(nx, nz);

            float cumWithGhost = totalSoFar + allowed;
            MoveBand ghostBand = ClassifyBand(cumWithGhost, maxAdvance, maxRush, hasChargeBand);
            ghostExtraDist = allowed;
            ghostOverlaps  = WouldOverlapAnyModel(ghostPos.Value, ghostFacing, _selectedModel, request, pt, paths);

            // #213: a path that would move THROUGH impassible terrain is invalid - a model can't cross it. Flag
            // it up front (red base + red line + un-clickable) instead of letting you place it and only blocking
            // Done. Folded into ghostOverlaps so the placement gate + red fill already treat it as "can't place".
            bool ghostCrossesImpassible = false;
            MovementUtilities.TerrainCrossing? ghostCrossing = null;
            if (!request.IgnoresImpassibleTerrain && bindings.TryGetValue(_selectedModel, out var impBinding))
            {
                var impPath = new List<Position>(paths.TryGetValue(_selectedModel, out var ip) ? ip : (IReadOnlyList<Position>)System.Array.Empty<Position>()) { ghostPos.Value };
                // Carry the per-waypoint travel facing (#150) so the swept-base impassible check runs against the
                // same oriented footprint the ghost draws - and the same one the authoritative Done gate now uses.
                // #282: committed waypoints keep the offsets they were placed with; only the ghost node rides
                // the live offset.
                var impOffsets = new List<float>(pt.GetModelFacingOffsets(_selectedModel))
                    { _manualOffsets.GetValueOrDefault(_selectedModel) };
                var impFacings = MovementFacingUtilities.WaypointFacings(_selectedModel.Position, impPath,
                    _selectedModel.Facing, impOffsets);
                ghostCrossing = MovementUtilities.FindFirstImpassibleCrossing(
                    new ModelMoveEntry(impBinding, impPath, impFacings), terrain);
                ghostCrossesImpassible = ghostCrossing != null;
            }
            ghostOverlaps |= ghostCrossesImpassible;

            // #468: the charge-only band. A step that ends past Rush is legal only as a charge - some model
            // of the unit (this ghost, or one already planned) within melee reach of an enemy. Refused here,
            // at the click, by the engine's own predicate, instead of at Done; and labelled either way, so
            // the orange band says what it is before anything is clicked.
            bool ghostChargeOnly = hasChargeBand && allowed > 0.001f
                && MovementUtilities.IsPastRush(cumWithGhost, maxRush);
            bool ghostChargeRefused = ghostChargeOnly && ChargeBandGate.RefusesPendingStep(
                pt.GetResultsAsList(EPathFacingDerivation.TravelDirection),
                new Dictionary<IModel, ChargeBandGate.PendingStep>
                    { [_selectedModel] = new ChargeBandGate.PendingStep(ghostPos.Value, ghostFacing) },
                id => request.BudgetFor(id).Item2, GetEnemyFootprintsForRequest(request));
            ghostOverlaps |= ghostChargeRefused;
            if (ghostChargeOnly)
                DrawTerrainReasonLabel(dl, ghostPos.Value, _selectedModel.BaseShape.CircumscribedRadiusInches,
                    ChargeBandGate.HEADER,
                    ghostChargeRefused ? ChargeBandGate.DetailRefused : ChargeBandGate.DETAIL_ALLOWED,
                    ghostChargeRefused ? ImpassibleTextCol : ChargeColor);

            // Preview line from anchor to ghost. #155/#213: red solid if the model's path (committed + this
            // ghost) crosses Dangerous OR Impassible terrain, dotted gray if it crosses Difficult, else band.
            bool ghDanger = committedCrossedDangerous.Contains(_selectedModel);
            bool ghDiff   = committedCrossedDifficult.Contains(_selectedModel);
            if ((dangerousActive || difficultActive) && bindings.TryGetValue(_selectedModel, out var selBinding))
            {
                var eff = new List<Position>(paths.TryGetValue(_selectedModel, out var sp) ? sp : (IReadOnlyList<Position>)System.Array.Empty<Position>()) { ghostPos.Value };
                var effEntry = new ModelMoveEntry(selBinding, eff);
                if (dangerousActive) ghDanger |= MovementUtilities.DoesPathCrossDangerousTerrain(effEntry, terrain);
                if (difficultActive) ghDiff   |= MovementUtilities.DoesPathCrossDifficultTerrain(effEntry, terrain);
            }
            var (ax, ay) = InchesToPixel(anchor.x, anchor.z);
            var (gx, gy) = InchesToPixel(nx, nz);
            if      (ghostCrossesImpassible) dl.AddLine(new Vector2(ax, ay), new Vector2(gx, gy), OverlapFill, 2.5f);
            else if (ghDanger) dl.AddLine(new Vector2(ax, ay), new Vector2(gx, gy), DangerPathCol, 2.5f);
            else if (ghDiff)   AddDottedLine(dl, new Vector2(ax, ay), new Vector2(gx, gy), DifficultPathCol, 2.5f);
            else               dl.AddLine(new Vector2(ax, ay), new Vector2(gx, gy), LineColorFor(ghostBand), 2f);

            // #317: the difficult-terrain shortfall - the pose this move would have taken without the clamp,
            // drawn first so the live ghost paints over it where the two overlap.
            var shortfallHint = DifficultShortfallPlan.Build(difficultClampKind, allowedIgnoringDifficult - allowed,
                GameWideConstants.DIFFICULT_TERRAIN_MOVE_CAP_INCHES);
            if (shortfallHint.Show)
            {
                var wouldBe = new Position(anchor.x + dx / dist * allowedIgnoringDifficult,
                                           anchor.z + dz / dist * allowedIgnoringDifficult);
                DrawDifficultShortfall(dl, _selectedModel, ghostPos.Value, wouldBe, ghostFacing);
                DrawTerrainReasonLabel(dl, wouldBe, _selectedModel.BaseShape.CircumscribedRadiusInches,
                    shortfallHint.Header, shortfallHint.Detail, ShortfallTextCol);
            }

            // Ghost base (true shape) + heading. #334: a ghost sitting inside the standoff band takes the
            // forced-charge tint, so the model itself says what it is about to commit to - checked here
            // rather than read from the contact pass below, which has not run for this frame yet.
            uint fill = ghostOverlaps ? OverlapFill
                : IsInsideStandoffBand(ghostPos.Value, _selectedModel.BaseShape, ghostFacing) ? StandoffGhostFill
                : FillColorFor(ghostBand);
            ModelBaseRenderer.DrawFilledImGui(dl, _selectedModel.BaseShape, new Vector2(gx, gy), _scale, fill, GhostOutline, 1.5f, ghostFacing);
            ModelBaseRenderer.DrawHeadingImGui(dl, _selectedModel.BaseShape, new Vector2(gx, gy), _scale, ghostFacing, GhostOutline);

            // Show WHERE an impassible-flagged path collides - the piece, the segment, and the oriented
            // footprint at first contact (which may be an earlier waypoint, not the node being placed).
            if (ghostCrossing is { } crossing)
                DrawImpassibleCrossing(dl, crossing, _selectedModel.BaseShape);

            // Cohesion warnings: indicators reflect would-be positions if user committed here
            var finalsWithGhost = BuildFinalPositions(paths, _selectedModel, ghostPos);
            DrawCohesionIndicators(dl, finalsWithGhost, _selectedModel);
        }

        // Group mode: rigidly rotate + translate the whole unit; one left-click commits a group step.
        // #333: the confirmation takes the table with it - passing overTable = false is what mutes the
        // group ghost's own commit / undo clicks, which read io.WantCaptureMouse rather than wantInput.
        if (group)
            DrawGroupGhostAndInput(dl, io, request, pt, paths, overTable && !_donePopupOpen, wantInput,
                maxAdvance, maxRush, maxCharge, hasChargeBand, advanceOnly, rushOnly,
                terrain, difficultActive, dangerousActive,
                committedCrossedDifficult, committedCrossedDangerous, bindings);

        // #334: measure the move against the standoff band now that both modes' pending positions exist, then
        // repaint the violated bands bright over the faint ones and link each trapped model to what traps it.
        // Runs after the ghost/phantom draw so the highlight sits on top of what it is explaining.
        Dictionary<IModel, Position>? standoffPending = null;
        if (group)
        {
            standoffPending = _groupGhostPositions;
        }
        else if (_selectedModel != null && ghostPos.HasValue)
        {
            standoffPending = new Dictionary<IModel, Position> { [_selectedModel] = ghostPos.Value };
        }
        MeasureStandoffContacts(request, pt, paths, standoffPending);
        DrawStandoffContacts(dl);

        // #155: dangerous-terrain badge pass, ghost-aware (the selected model's live ghost in single mode /
        // every live phantom in group mode counts as a pending final segment). Draws a warning badge beside
        // each model whose path would cross Dangerous terrain and counts them for the panel line. (The
        // difficult-terrain warnings are set at the clamp sites via _frameDifficult* since only the clamp
        // knows whether a model was capped-while-crossing or stopped at the edge.)
        int dangerousCrossers = 0;
        if (dangerousActive)
        {
            foreach (var kvp in paths)
            {
                IModel m = kvp.Key;
                if (!bindings.TryGetValue(m, out var binding)) continue;

                Position pathEnd = kvp.Value.Count > 0 ? kvp.Value[^1] : m.Position;
                Position? pending = null;
                if (group && _groupGhostPositions != null && _groupGhostPositions.TryGetValue(m, out var phantom))
                    pending = phantom;
                else if (!group && ReferenceEquals(m, _selectedModel) && ghostPos.HasValue)
                    pending = ghostPos.Value;

                var positions = new List<Position>(kvp.Value);
                if (pending.HasValue && Position.GetDistance2D(pathEnd, pending.Value) > 0.0001f)
                    positions.Add(pending.Value);
                if (positions.Count == 0) continue; // not moving - no roll

                var entry = new ModelMoveEntry(binding, positions);
                if (MovementUtilities.DoesPathCrossDangerousTerrain(entry, terrain))
                {
                    dangerousCrossers++;
                    DrawDangerBadge(dl, positions[^1], m.BaseShape.CircumscribedRadiusInches);
                }
            }
        }

        // 3b) Targeting overlay (toggle, on by default) — combines ranged + melee
        if (_showTargeting)
            DrawTargeting(dl, screenW, screenH, request, pt, paths, ghostPos, ghostExtraDist, group);

        // #162: snapshot planned positions for the tactical overlay (pips / counts / distance readout).
        _committedSnapshot.Clear();
        _ghostSnapshot.Clear();
        foreach (var snapModel in paths.Keys)
        {
            Position committed = pt.GetModelLastPathPosition(snapModel);
            _committedSnapshot[snapModel] = committed;

            Position ghost = committed;
            if (group && _groupGhostPositions != null && _groupGhostPositions.TryGetValue(snapModel, out var ph))
                ghost = ph;
            else if (!group && ReferenceEquals(snapModel, _selectedModel) && ghostPos.HasValue)
                ghost = ghostPos.Value;
            _ghostSnapshot[snapModel] = ghost;
        }
        // #280: mark which request the snapshots belong to, so the preview publisher never pairs a
        // new request's paths with a stale ghost snapshot (Draw can lag Resolve while animations
        // hold the resolver overlay closed).
        _snapshotRequest = request;

        // 4) Mouse / keyboard input (single mode — group mode handles its own clicks above)
        if (!group && overTable && !io.WantCaptureMouse && !_donePopupOpen)
        {
            // Left-click: if it lands on a DIFFERENT model's footprint, select that model (#295);
            // otherwise place a waypoint for the selected model at the clamped ghost position (blocked
            // if it would overlap another model). A click on the selected model's own footprint places,
            // never re-selects -- a big base must be able to take a step shorter than its own extent.
            // Left-click places in BOTH single and group mode (consistency). `hoveredModel` is the same
            // hit test the highlight drew with, so what lights up is exactly what a click selects.
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                if (hoveredModel != null && !ReferenceEquals(hoveredModel, _selectedModel))
                {
                    _selectedModel = hoveredModel;
                }
                else if (_selectedModel != null && ghostPos.HasValue && !ghostOverlaps)
                {
                    float totalSoFar = pt.GetTotalDistanceMoved(_selectedModel);
                    float cap = ChargeBandGate.MoveCap(advanceOnly, rushOnly, maxAdvance, maxRush, maxCharge);
                    if (cap - totalSoFar > 0.001f)
                        pt.AddStep(_selectedModel, ghostPos.Value, _manualOffsets.GetValueOrDefault(_selectedModel));
                }
            }

            // Right-click clears the selected model's last waypoint, if any (right-click clears the
            // last path point in ALL modes — the app-wide undo gesture, #343).
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Right) && _selectedModel != null
                && paths.TryGetValue(_selectedModel, out var selList) && selList.Count > 0)
            {
                pt.RemoveLastStep(_selectedModel);
            }
        }

        // #343 canonical scheme: Backspace = back out, right-click = undo. Backspace's undo role
        // (#248's undo-first-back-second) is gone — the same key must not undo in one resolver and
        // abandon the work in another (deployment's Backspace was always back-only). Edge-only (#240);
        // only where AllowCancel (player-chosen moves; mandatory moves have no back-destination).
        // Esc never cancels here: it opens the in-game menu, so you can reach Options mid-plan
        // without losing the path.
        if (wantInput && request.AllowCancel && ResolverHotkeys.IsBackPressed())
        {
            CompleteCancelled(tcs);
            return;
        }

        // R / Shift+R rotates the selected model's facing — an offset from its direction of travel (#150).
        if (!group && wantInput && _selectedModel != null && ImGui.IsKeyPressed(ImGuiKey.R))
        {
            bool shift = ImGui.IsKeyDown(ImGuiKey.LeftShift) || ImGui.IsKeyDown(ImGuiKey.RightShift);
            _manualOffsets[_selectedModel] = _manualOffsets.GetValueOrDefault(_selectedModel)
                + (shift ? GroupRotationStep : -GroupRotationStep);
        }

        // #326: Up/Down and Tab/Shift+Tab walk the roster. Space is NOT bound here -- it is Confirm
        // (#295), and the roster in the panel is what makes the set of models discoverable in the first
        // place; the key is the shortcut for players who have found it, not the only way in.
        if (!group && wantInput)
        {
            int cycle = ResolverHotkeys.CycleDelta();
            if (cycle != 0)
            {
                var roster = LivingModels(request);
                int index = ModelRoster.Cycle(roster.FindIndex(m => ReferenceEquals(m, _selectedModel)),
                    roster.Count, cycle);
                if (index >= 0) _selectedModel = roster[index];
            }
        }

        // G toggles Group/Single for the rest of the game (shared with deployment).
        if (wantInput && ImGui.IsKeyPressed(ImGuiKey.G))
            _formationMode.Toggle();

        DrawInfoPanel(screenW, request, pt, tcs, terrain, dangerousCrossers,
            _frameDifficultCrossing, _frameDifficultStopped,
            difficultActive ? committedCrossedDifficult : new HashSet<IModel>(), hoveredModel);
    }

    /// <summary>
    /// The unit's living models in roster order — the order <see cref="Resolve"/> picks the initial
    /// selection from, and the order the panel numbers "Model 1..N" in. Taken from the unit's model
    /// bindings rather than the path map, whose iteration order a dictionary does not promise.
    /// </summary>
    private static List<IModel> LivingModels(DefineMovementPathRequest request) =>
        request.UnitDataBinding.GetValue().ModelBindings
            .Select(mb => mb.GetValue() as IModel)
            .Where(m => m != null && m.GetIsAlive())
            .Select(m => m!)
            .ToList();

    /// <summary>
    /// #326: single-mode control hints. Switching models is spelled out as the keys, because the roster
    /// above these lines already shows that clicking a row does it; clicking the model on the table still
    /// works and is advertised on the roster header's tooltip and in Esc -> Options.
    /// </summary>
    private static void DrawSingleModeHints()
    {
        ImGui.TextDisabled($"{ResolverHotkeys.CycleHint}: pick model   L-click: place waypoint");
        ImGui.TextDisabled("R-click: undo   Backspace: back");
    }

    private static readonly float GroupRotationStep = MathF.PI / 12f; // 15° per wheel notch / key press
    private const float GroupMoveSafetyMargin = 0.005f; // keep the farthest model just under its cap

    /// <summary>
    /// Group mode: previews the whole unit rigidly rotated (wheel / R) and translated so its centroid
    /// follows the cursor, with the translation scaled back so no model exceeds its remaining move
    /// (true per-model travel). A left-click appends one waypoint per model when every phantom sits in
    /// a legal spot; otherwise the phantoms turn red and the click is a no-op.
    /// </summary>
    private void DrawGroupGhostAndInput(ImDrawListPtr dl, ImGuiIOPtr io,
        DefineMovementPathRequest request, PathTemplate pt,
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths,
        bool overTable, bool wantInput,
        float maxAdvance, float maxRush, float maxCharge, bool hasChargeBand, bool advanceOnly, bool rushOnly,
        List<ITerrain> terrain, bool difficultActive, bool dangerousActive,
        HashSet<IModel> committedCrossedDifficult, HashSet<IModel> committedCrossedDangerous,
        Dictionary<IModel, DataBinding<ModelData>> bindings)
    {
        var models = paths.Keys.ToList();
        if (models.Count == 0) return;

        // Rotation input: wheel both ways; R clockwise, Shift+R counter-clockwise. Ctrl+Wheel cycles
        // the target formation (#277): index 0 keeps the unit's current shape (pure rigid move), the
        // rest re-form the unit into a FormationLibrary shape as it moves.
        var (rotationDelta, formationDelta) = GroupInput.Read(!io.WantCaptureMouse, !io.WantCaptureKeyboard);
        if (rotationDelta != 0f) { _groupRotation += rotationDelta; _groupFacingAngle += rotationDelta; }
        // #409: the catalog is built at the bases' true extents and the standard spacing, and a pick is laid
        // out by GroupReform below, so a picked formation is spaced exactly like a re-form. (Circumscribing
        // radii spaced a 35x60mm rider as if it were a 70mm round base.)
        if (_formationCycle == null)
            _formationCycle = FormationCycle.FromCatalog(
                GroupReform.LegalPartitions(models.Select(m => m.BaseShape).ToList()), includeCurrentShape: true);
        if (formationDelta != 0) _formationCycle.Cycle(formationDelta);

        var lastPositions = new List<Position>(models.Count);
        var budgets = new List<float>(models.Count);
        foreach (var m in models)
        {
            lastPositions.Add(pt.GetModelLastPathPosition(m));
            // #093: each model's own cap (a joined hero's Fast/Slow), so the group step is bottlenecked by
            // whichever model has the least remaining budget. Land just shy of the cap so a model that
            // travels its full allowance still classifies as Advance (not Rush) and clears the engine's
            // shoot-after-advance gate — matches single mode.
            var (mAdvance, mRush, mCharge) = request.BudgetFor(m.ID);
            float cap = ChargeBandGate.MoveCap(advanceOnly, rushOnly, mAdvance, mRush, mCharge);
            // #155: a model whose committed path already crossed difficult terrain has its whole move
            // capped at 6" total - fold that into its group budget (the clamp margin keeps the plan's
            // budget-limited steps under what ClampTravelForDifficultTerrain will allow below).
            if (difficultActive && committedCrossedDifficult.Contains(m))
                cap = MathF.Min(cap, GameWideConstants.DIFFICULT_TERRAIN_MOVE_CAP_INCHES
                    - MovementUtilities.DIFFICULT_TERRAIN_CLAMP_MARGIN_INCHES);
            budgets.Add(cap - pt.GetTotalDistanceMoved(m) - GroupMoveSafetyMargin);
        }

        // #094: if the unit is out of coherency (e.g. a model died mid-unit), re-form the group ghost into a
        // legal shape by contracting toward the centroid the least amount needed, so one click moves them
        // into coherency. The rigid transform then rides on this repaired base, but the per-model budget is
        // still measured from each model's REAL start (lastPositions), so the cohesion correction plus the
        // move can never push any model past its cap. Coherent units skip this and keep the pure rigid path.
        var startPairs = new List<(IModel model, Position pos)>(models.Count);
        for (int i = 0; i < models.Count; i++) startPairs.Add((models[i], lastPositions[i]));
        // Circumscribing radii: the layout/repair packs by a conservative bounding circle so rectangular
        // bases don't overlap (the authoritative move is re-validated shape-aware by the server). #150.
        var radii = models.Select(m => m.BaseShape.CircumscribedRadiusInches).ToList();
        IReadOnlyList<Position> basePositions = lastPositions;
        var departing = models.Select(m => DepartingFacing(pt, paths, m)).ToList();
        ModelID? heroId = request.UnitDataBinding.GetValue().JoinedHeroModelId;
        int heroIndex = heroId is { } hid ? models.FindIndex(m => m.ID == hid) : -1;
        Float2? morphHeading = null;
        if (_formationCycle is { IsCurrentShape: false })
        {
            // #409: the picked shape is laid out across ONE heading at true extents, by the same code as a
            // re-form: the unit's facing turned by the wheel, or with "Optimize formation for distance" on, the steadied
            // direction of travel. Already oriented, so no rotation is applied on top below.
            Position c0 = GroupFormationUtilities.Centroid(lastPositions);
            Float2 heading;
            if (_reformToTurn)
            {
                float mtx = 0f, mtz = 0f;
                if (overTable && !io.WantCaptureMouse)
                {
                    var (mx, mz) = PixelToInches(io.MousePos.X, io.MousePos.Y);
                    mtx = mx - c0.x;
                    mtz = mz - c0.z;
                }
                heading = RotateFloat2(SteadyTravel(mtx, mtz, departing).travel, _groupFacingAngle);
            }
            else
                heading = RotateFloat2(AverageFacing(departing), _groupRotation);
            GroupReform.Prepared? prepared = PrepareReform(models, lastPositions, heading, heroIndex);
            if (prepared?.SlotsFor(_formationCycle.Selected.Name) is { } slots)
            {
                basePositions = slots;
                morphHeading = prepared.Heading;
            }
        }
        if (_formationCycle is { IsCurrentShape: false } && morphHeading == null)
        {
            // Fallback for a pick GroupReform could not lay out legally (mixed bases): the old
            // circumscribing-radius layout, facing the direction of travel.
            // #277: a picked formation becomes the base shape; the rigid transform + budget solve then
            // carry the unit into it. The two-array PlanGroupMove measures each model's travel from its
            // real start — the same mechanism the coherency repair rides — so re-forming can never push
            // a model past its cap. Slots are assigned nearest-first to keep the morph travel small.
            var offsets = FormationLibrary.PlanFormationOffsets(
                lastPositions, radii, radii, _formationCycle.Selected.RowCounts, gap: 0.1f);
            Position c0 = GroupFormationUtilities.Centroid(lastPositions);
            var formed = new Position[models.Count];
            for (int i = 0; i < models.Count; i++)
                formed[i] = new Position(c0.x + offsets[i].dx, c0.z + offsets[i].dz);
            basePositions = formed;
        }
        else if (morphHeading == null && CheckCohesion(startPairs).Any)
        {
            basePositions = GroupFormationUtilities.RepairCoherencyByContraction(
                lastPositions, radii,
                GameWideConstants.MAX_MODEL_DISTANCE_FROM_ANY_OTHER_MODEL_INCHES,
                GameWideConstants.MAX_MODEL_DISTANCE_FROM_ALL_OTHER_MODELS_INCHES);
        }

        Position pivot = GroupFormationUtilities.Centroid(basePositions);
        float cos = MathF.Cos(_groupRotation), sin = MathF.Sin(_groupRotation);
        if (morphHeading != null) { cos = 1f; sin = 0f; } // the wheel is already in the layout's heading

        // Desired translation moves the centroid under the cursor (none when the mouse is off-table).
        float desiredTx = 0f, desiredTz = 0f;
        if (overTable && !io.WantCaptureMouse)
        {
            var (mx, mz) = PixelToInches(io.MousePos.X, io.MousePos.Y);
            desiredTx = mx - pivot.x;
            desiredTz = mz - pivot.z;
        }

        var plan = GroupFormationUtilities.PlanGroupMove(basePositions, lastPositions, budgets, pivot, cos, sin, desiredTx, desiredTz);

        // #409: a step that cannot be made rigidly - the shared heading would swing long bases into their
        // neighbours, or the wheel's arc runs an outer model out of move - re-forms the unit to face the
        // heading instead of refusing. The re-formed shape becomes the base of the same two-array solve,
        // already oriented, so every clamp and gate below runs on it unchanged.
        Float2? reformHeading = morphHeading;
        string? reformName = null;
        // #409: by default the unit's current shape moves as one rigid body - the drag slides it, the wheel
        // turns it, and each base keeps its own facing turned by the wheel, so a step can never swing a
        // base into its neighbour and the formation looks exactly the same wherever the cursor goes.
        // Facing the direction of travel instead (and re-forming to make that fit) is the opt-in below.
        Float2[]? rigidFacings = null;
        if (_formationCycle is { IsCurrentShape: true } && !_reformToTurn)
        {
            rigidFacings = new Float2[models.Count];
            for (int i = 0; i < models.Count; i++)
                rigidFacings[i] = RotateFloat2(DepartingFacing(pt, paths, models[i]), _groupRotation);
        }
        else if (_formationCycle is { IsCurrentShape: true })
        {
            // The heading is the direction from the unit's centre to the cursor, which spins wildly for a
            // cursor near the centre - and a re-formed unit is laid out along it, so the whole formation
            // spun too. Inside a small radius the last steady direction holds (the wheel still turns it).
            var (travel, held) = SteadyTravel(desiredTx, desiredTz, departing);
            Float2 rigidHeading = RotateFloat2(travel, _groupFacingAngle);
            // Held, the heading no longer follows the step's own travel, so it is imposed on the step.
            if (held) reformHeading = rigidHeading;
            var sharedFacing = Enumerable.Repeat(rigidHeading, models.Count).ToList();
            bool rigidClear = plan.WithinBudget;
            if (rigidClear)
                MarkGroupSelfOverlaps(models, pt, paths, lastPositions, plan.NewPositions, sharedFacing,
                    new bool[models.Count], ref rigidClear);
            if (!rigidClear)
            {
                Position? target = overTable && !io.WantCaptureMouse
                    ? new Position(pivot.x + desiredTx, pivot.z + desiredTz) : null;
                GroupReform.Prepared? prepared = PrepareReform(models, lastPositions, rigidHeading, heroIndex);
                if (prepared?.Solve(budgets, target, preferred: _reformPreferred) is { } reform)
                {
                    basePositions = reform.Slots;
                    pivot = GroupFormationUtilities.Centroid(basePositions);
                    cos = 1f; sin = 0f;
                    if (target is { } t) { desiredTx = t.x - pivot.x; desiredTz = t.z - pivot.z; }
                    plan = GroupFormationUtilities.PlanGroupMove(basePositions, lastPositions, budgets, pivot, cos, sin, desiredTx, desiredTz);
                    reformHeading = prepared.Heading;
                    reformName = reform.Name;
                }
            }
        }
        _frameReformName = reformName;
        _reformPreferred = reformName;
        IReadOnlyList<Position> newPositions = plan.NewPositions;

        // #155: the budget solve above can't see terrain or other units. If any phantom's step would violate
        // the difficult-terrain cap (entering caps that model's total move at 6"; an unaffordable entry stops
        // short of the edge) or slide through another unit's base, pull the applied translation back further -
        // bisected with those clamps as the feasibility test, so the group preview never proposes a step the
        // validator would reject. If even the rotation alone is infeasible, the step is invalid outright (same
        // treatment as an over-budget rotation).
        bool enemyClampActive = !request.CanMoveThroughEnemies;
        bool clampActive = difficultActive || enemyClampActive;
        bool terrainBlocked = false;
        // #317: the same step solved with the difficult-terrain clamp off - the gray "where you'd be" phantoms.
        Position[]? difficultFreePositions = null;
        if (clampActive)
        {
            float appliedTx = desiredTx * plan.TranslationScale;
            float appliedTz = desiredTz * plan.TranslationScale;

            Position[] PositionsAt(float s)
            {
                var arr = new Position[models.Count];
                for (int i = 0; i < models.Count; i++)
                    arr[i] = GroupFormationUtilities.RigidTransform(
                        basePositions[i], pivot, cos, sin, appliedTx * s, appliedTz * s);
                return arr;
            }

            Float2 StepFacing(Position from, Position to, int i) =>
                rigidFacings?[i] ?? reformHeading ?? RotateFloat2(TravelFacing(from, to, models[i].Facing), _groupFacingAngle);

            // #341: each phantom's DEPARTING attitude - where its base is standing right now, at the offset
            // its last committed step was placed with. The live group rotation belongs to the step being
            // placed, so the enemy clamp must not measure it against the ground the unit is still on.
            var departFacings = new Float2[models.Count];
            for (int i = 0; i < models.Count; i++)
                departFacings[i] = DepartingFacing(pt, paths, models[i]);

            // #317: `includeDifficult: false` re-runs the identical solve with only the difficult-terrain
            // clamp switched off, which is exactly the counterfactual the gray shortfall phantoms show.
            bool Feasible(IReadOnlyList<Position> candidate, bool includeDifficult = true)
            {
                for (int i = 0; i < models.Count; i++)
                {
                    Position from = lastPositions[i];
                    Position to = candidate[i];
                    float stepDist = Position.GetDistance2D(from, to);
                    if (stepDist <= 0.0001f) continue;
                    Float2 facing = StepFacing(from, to, i);
                    if (difficultActive && includeDifficult)
                    {
                        float allowedDist = MovementUtilities.ClampTravelForDifficultTerrain(
                            new Float2(from.x, from.z), new Float2(to.x, to.z),
                            pt.GetTotalDistanceMoved(models[i]), committedCrossedDifficult.Contains(models[i]),
                            models[i].BaseShape, facing, terrain, ignoresDifficultTerrain: false);
                        if (stepDist > allowedDist + 0.001f) return false;
                    }
                    if (enemyClampActive)
                    {
                        float dirX = (to.x - from.x) / stepDist, dirZ = (to.z - from.z) / stepDist;
                        float enemyAllowed = EnemyClampTravel(from, dirX, dirZ, stepDist, models[i],
                            departFacings[i], facing, request);
                        if (stepDist > enemyAllowed + 0.001f) return false;
                    }
                    // #291: no model of the group may end with its base off the table. Reported as
                    // infeasible rather than clamped per-model, so LargestFeasibleScale shrinks the whole
                    // step and the formation keeps its shape - the same way terrain and enemies are handled.
                    {
                        float dirX = (to.x - from.x) / stepDist, dirZ = (to.z - from.z) / stepDist;
                        float tableAllowed = MovementUtilities.ClampTravelToTable(from, dirX, dirZ, stepDist,
                            models[i].BaseShape, facing);
                        if (stepDist > tableAllowed + 0.001f) return false;
                    }
                }
                return true;
            }

            if (!Feasible(newPositions))
            {
                if (!Feasible(PositionsAt(0f)))
                    terrainBlocked = true;
                else
                    newPositions = PositionsAt(
                        GroupFormationUtilities.LargestFeasibleScale(s => Feasible(PositionsAt(s))));
            }

            // Difficult-terrain warning state: read each phantom's clamp Kind on its DESIRED (budget-feasible,
            // pre-terrain-clamp) segment so the panel can say "moving through" vs "stopped at the edge".
            if (difficultActive)
            {
                var desired = PositionsAt(1f);
                for (int i = 0; i < models.Count; i++)
                {
                    Position from = lastPositions[i];
                    if (Position.GetDistance2D(from, desired[i]) <= 0.0001f) continue;
                    var clamp = MovementUtilities.ClampTravelForDifficultTerrainDetailed(
                        new Float2(from.x, from.z), new Float2(desired[i].x, desired[i].z),
                        pt.GetTotalDistanceMoved(models[i]), committedCrossedDifficult.Contains(models[i]),
                        models[i].BaseShape, StepFacing(from, desired[i], i), terrain, ignoresDifficultTerrain: false);
                    if (clamp.Kind == MovementUtilities.EDifficultClampKind.CappedCrossing) _frameDifficultCrossing = true;
                    else if (clamp.Kind == MovementUtilities.EDifficultClampKind.StoppedShortOfEdge) _frameDifficultStopped = true;
                }

                // #317: and where the step WOULD have landed with difficult terrain out of the picture. Solved
                // the same way the real step is (whole-formation scale-back, not per-model), so the phantoms
                // keep the unit's shape; a step the OTHER clamps shortened comes back identical to the real
                // one and no shortfall is drawn, which is right - the terrain didn't cost them that.
                if (Feasible(PositionsAt(1f), includeDifficult: false))
                    difficultFreePositions = PositionsAt(1f);
                else if (Feasible(PositionsAt(0f), includeDifficult: false))
                    difficultFreePositions = PositionsAt(GroupFormationUtilities.LargestFeasibleScale(
                        s => Feasible(PositionsAt(s), includeDifficult: false)));
            }
        }

        // Publish the live phantom positions so the targeting overlay can draw ghost-aware fire lines
        // for the whole unit (updates as the mouse moves, before any step is committed).
        var ghostMap = new Dictionary<IModel, Position>(models.Count);
        for (int i = 0; i < models.Count; i++) ghostMap[models[i]] = newPositions[i];
        _groupGhostPositions = ghostMap;

        IUnit ownUnit = request.UnitDataBinding.GetValue();
        bool allValid = plan.WithinBudget && !terrainBlocked;
        var blocked = new bool[models.Count];
        // Group mode moves the unit as ONE body, so every phantom shares one heading: the unit's own
        // direction of travel (its centroid delta), rotated by the accumulated manual offset. Deriving it
        // per model from that model's travel scattered the facings whenever the models' travels diverged -
        // a formation morph or a coherency repair sends each model a different way, and a unit re-formed
        // out of a scattered deployment ended up facing every direction at once. For a rigid translation
        // the two derivations agree, so plain drags are unchanged.
        // A re-formed step (#409) was laid out for its heading, so it keeps that one rather than re-deriving
        // it from a translation the clamps may have shortened to nothing.
        Float2 stepHeading = reformHeading ?? RotateFloat2(GroupFormationUtilities.GroupHeading(
            lastPositions, newPositions, models.Select(m => m.Facing).ToList()), _groupFacingAngle);
        var groupFacings = new Float2[models.Count];
        // The offset committed with each model's step must land that model's travel-derived facing
        // (MovementFacingUtilities.WaypointFacings, the executed result's derivation) on the shared
        // heading, so the move that plays is the move the phantoms showed.
        var stepOffsets = new float[models.Count];
        float headingAngle = MathF.Atan2(stepHeading.Y, stepHeading.X);
        bool anyMovement = false;
        for (int i = 0; i < models.Count; i++)
        {
            var rawPath = new List<Position>(paths[models[i]]) { newPositions[i] };
            Float2 rawTravel = MovementFacingUtilities.WaypointFacings(
                models[i].Position, rawPath, models[i].Facing)[^1];
            float targetAngle = rigidFacings is { } rf ? MathF.Atan2(rf[i].Y, rf[i].X) : headingAngle;
            stepOffsets[i] = targetAngle - MathF.Atan2(rawTravel.Y, rawTravel.X);
            groupFacings[i] = RotateFloat2(rawTravel, stepOffsets[i]);
            blocked[i] = GroupPositionBlocked(newPositions[i], models[i].BaseShape, groupFacings[i], ownUnit);
            // #213: also block a phantom whose PATH crosses impassible terrain (GroupPositionBlocked only
            // checks the END position sitting on it). Red base + red line + no commit, same as any block.
            if (!blocked[i] && !request.IgnoresImpassibleTerrain && bindings.TryGetValue(models[i], out var gimpB))
            {
                var gimpPath = new List<Position>(paths.TryGetValue(models[i], out var gp) ? gp : (IReadOnlyList<Position>)System.Array.Empty<Position>()) { newPositions[i] };
                // #282: carry the per-waypoint facings (stored offsets + this model's live offset for the
                // phantom node) so the swept-base check runs against the same oriented footprints the
                // phantoms draw and the Done gate validates - without them a rotated rect base could
                // preview legal and fail Done.
                var gimpOffsets = new List<float>(pt.GetModelFacingOffsets(models[i])) { stepOffsets[i] };
                var gimpFacings = MovementFacingUtilities.WaypointFacings(models[i].Position, gimpPath,
                    models[i].Facing, gimpOffsets);
                if (MovementUtilities.FindFirstImpassibleCrossing(new ModelMoveEntry(gimpB, gimpPath, gimpFacings), terrain)
                        is { } groupCrossing)
                {
                    blocked[i] = true;
                    // Same "show me why" as single mode: piece + contact footprint for each flagged phantom.
                    DrawImpassibleCrossing(dl, groupCrossing, models[i].BaseShape);
                }
            }
            if (blocked[i]) allValid = false;
            if (Position.GetDistance2D(lastPositions[i], newPositions[i]) > 0.001f) anyMovement = true;
        }

        // The shared preview and the standoff check read these rather than re-deriving a facing from travel.
        var facingMap = new Dictionary<IModel, Float2>(models.Count);
        for (int i = 0; i < models.Count; i++) facingMap[models[i]] = groupFacings[i];
        _groupGhostFacings = facingMap;

        // #399: and the pair the loop above cannot see - two models of THIS unit landing on top of each
        // other. GroupPositionBlocked skips the moving unit outright ("my own cohesion governs my models'
        // spacing"), but cohesion is a MAXIMUM-distance rule: two models 0" apart satisfy it perfectly.
        // The engine's ValidateNoSelfOverlap catches it at Done; nothing caught it while placing, so the
        // step committed and only the Done gate complained, pointing at a waypoint already on the table.
        //
        // The case that surfaced it is specific to non-circular bases: a group step turns every phantom
        // to ONE shared heading, so dragging a rank of rectangles sideways swings each 2.36"-long base
        // across its neighbours while their centres keep the spacing they had. Circles are
        // rotation-invariant and never showed it, which is why it read as a jetbike bug.
        (Position at, float radiusInches)? selfOverlapAnchor = MarkGroupSelfOverlaps(
            models, pt, paths, lastPositions, newPositions, groupFacings, blocked, ref allValid);
        // One label for the unit, not one per flagged model - a copy over every phantom of a stacked
        // rank buries the formation in text, the same reason the difficult-terrain shortfall shows one.
        if (selfOverlapAnchor is { } stack)
            DrawTerrainReasonLabel(dl, stack.at, stack.radiusInches,
                SelfOverlapLabel.HEADER, SelfOverlapLabel.DETAIL, ImpassibleTextCol);

        // #468: the charge-only band, group form - the step is refused when any phantom ends past its own
        // Rush budget and no model of the unit would be within melee reach of an enemy (see single mode).
        // One label for the unit, over the formation's centre.
        bool groupChargeRefused = false;
        if (anyMovement && plan.WithinBudget && !terrainBlocked)
        {
            bool anyPastRush = false;
            var pending = new Dictionary<IModel, ChargeBandGate.PendingStep>(models.Count);
            for (int i = 0; i < models.Count; i++)
            {
                pending[models[i]] = new ChargeBandGate.PendingStep(newPositions[i], groupFacings[i]);
                var (_, mRush, mCharge) = request.BudgetFor(models[i].ID);
                float cum = pt.GetTotalDistanceMoved(models[i]) + Position.GetDistance2D(lastPositions[i], newPositions[i]);
                anyPastRush |= mCharge > mRush + 0.0001f && MovementUtilities.IsPastRush(cum, mRush);
            }
            if (anyPastRush)
            {
                groupChargeRefused = ChargeBandGate.RefusesPendingStep(
                    pt.GetResultsAsList(EPathFacingDerivation.TravelDirection), pending,
                    id => request.BudgetFor(id).Item2, GetEnemyFootprintsForRequest(request));
                if (groupChargeRefused) allValid = false;
                float labelRadius = 0f;
                foreach (var m in models) labelRadius = MathF.Max(labelRadius, m.BaseShape.CircumscribedRadiusInches);
                DrawTerrainReasonLabel(dl, GroupFormationUtilities.Centroid(newPositions), labelRadius,
                    ChargeBandGate.HEADER,
                    groupChargeRefused ? ChargeBandGate.DetailRefused : ChargeBandGate.DETAIL_ALLOWED,
                    groupChargeRefused ? ImpassibleTextCol : ChargeColor);
            }
        }

        // #317: difficult-terrain shortfall pass - one pale phantom per model that the terrain held back, each
        // linked to its real phantom by a dotted gray line, with ONE label for the unit (a copy per model would
        // bury the formation in text). Drawn before the real phantoms so those paint over it where they overlap.
        if (difficultFreePositions != null)
        {
            float maxShortfall = 0f, labelX = 0f, labelZ = 0f, labelRadius = 0f;
            int shortfallCount = 0;
            for (int i = 0; i < models.Count; i++)
            {
                float missed = Position.GetDistance2D(newPositions[i], difficultFreePositions[i]);
                if (missed < DifficultShortfallPlan.MIN_SHORTFALL_INCHES) continue;
                Float2 wouldBeFacing = groupFacings[i];
                DrawDifficultShortfall(dl, models[i], newPositions[i], difficultFreePositions[i], wouldBeFacing);
                maxShortfall = MathF.Max(maxShortfall, missed);
                labelX += difficultFreePositions[i].x;
                labelZ += difficultFreePositions[i].z;
                labelRadius = MathF.Max(labelRadius, models[i].BaseShape.CircumscribedRadiusInches);
                shortfallCount++;
            }
            // A unit can have models in both cases at once (one wading in, one already out of move); the
            // cap sentence is the one that explains the shape of the whole step, so it wins.
            var groupHint = DifficultShortfallPlan.Build(
                _frameDifficultCrossing ? MovementUtilities.EDifficultClampKind.CappedCrossing
                                        : MovementUtilities.EDifficultClampKind.StoppedShortOfEdge,
                maxShortfall, GameWideConstants.DIFFICULT_TERRAIN_MOVE_CAP_INCHES);
            if (shortfallCount > 0 && groupHint.Show)
                DrawTerrainReasonLabel(dl, new Position(labelX / shortfallCount, labelZ / shortfallCount),
                    labelRadius, groupHint.Header, groupHint.Detail, ShortfallTextCol);
        }

        // Pending ghost: line from each model's last spot to its new spot + a base circle, band-coloured
        // (red when that phantom is blocked or the rotation alone busts the move budget). #155: a phantom
        // whose path crosses Dangerous terrain draws solid red, one crossing Difficult draws dotted gray -
        // but a blocked/over-budget phantom keeps its overlap-red so the "can't place here" signal wins.
        for (int i = 0; i < models.Count; i++)
        {
            float stepDist = Position.GetDistance2D(lastPositions[i], newPositions[i]);
            float cum = pt.GetTotalDistanceMoved(models[i]) + stepDist;
            MoveBand band = ClassifyBand(cum, maxAdvance, maxRush, hasChargeBand);
            bool bad = blocked[i] || !plan.WithinBudget || terrainBlocked
                || (groupChargeRefused && band == MoveBand.Charge);
            uint fill = bad ? OverlapFill : FillColorFor(band);

            bool danger = committedCrossedDangerous.Contains(models[i]);
            bool diff   = committedCrossedDifficult.Contains(models[i]);
            if (!bad && (dangerousActive || difficultActive) && bindings.TryGetValue(models[i], out var b))
            {
                var eff = new List<Position>(paths[models[i]]) { newPositions[i] };
                var e = new ModelMoveEntry(b, eff);
                if (dangerousActive) danger |= MovementUtilities.DoesPathCrossDangerousTerrain(e, terrain);
                if (difficultActive) diff   |= MovementUtilities.DoesPathCrossDifficultTerrain(e, terrain);
            }

            var (sx, sy) = InchesToPixel(lastPositions[i].x, lastPositions[i].z);
            var (nx, ny) = InchesToPixel(newPositions[i].x, newPositions[i].z);
            var pa = new Vector2(sx, sy); var pb = new Vector2(nx, ny);
            if      (bad)          dl.AddLine(pa, pb, OverlapFill, 2f);
            else if (danger)       dl.AddLine(pa, pb, DangerPathCol, 2.5f);
            else if (diff)         AddDottedLine(dl, pa, pb, DifficultPathCol, 2.5f);
            else                   dl.AddLine(pa, pb, LineColorFor(band), 2f);
            // Heading (#150): the step's direction of travel, rotated by the accumulated group offset (computed above).
            Float2 groupFacing = groupFacings[i];
            ModelBaseRenderer.DrawFilledImGui(dl, models[i].BaseShape, new Vector2(nx, ny), _scale, fill, GhostOutline, 1.5f, groupFacing);
            ModelBaseRenderer.DrawHeadingImGui(dl, models[i].BaseShape, new Vector2(nx, ny), _scale, groupFacing, GhostOutline);
        }

        // Commit on left-click when every phantom is legal and something actually moves.
        if (overTable && !io.WantCaptureMouse && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
            && allValid && anyMovement)
        {
            for (int i = 0; i < models.Count; i++)
                pt.AddStep(models[i], newPositions[i], stepOffsets[i]); // #282: this step keeps this attitude
            _groupRotation = 0f;
            _groupFacingAngle = 0f;
            _reformHeldTravel = null;
            _reformPreferred = null;
            // #277: the committed step baked the picked shape into the waypoints — it IS the current
            // shape now, so further dragging is rigid until the player cycles again.
            _formationCycle?.Reset();
        }

        // Right-click clears the last group waypoint (one per model), if any — mirrors single mode,
        // so right-click clears the last path point in ALL modes (the app-wide undo gesture, #343).
        if (overTable && !io.WantCaptureMouse && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            foreach (var m in models)
                if (paths.TryGetValue(m, out var list) && list.Count > 0)
                    pt.RemoveLastStep(m);
        }
    }

    /// <summary>True if <paramref name="shape"/> at <paramref name="p"/> facing <paramref name="facing"/>
    /// would overlap a live model of another unit or sit on impassible terrain — measured by the true
    /// oriented footprints (#150), not a bounding circle. Same-unit models are ignored (the group moves
    /// rigidly, so internal spacing is preserved).</summary>
    // #409: the re-form candidates for the last heading asked about. Building them costs a few milliseconds
    // (exact footprint gaps), so they are kept while the heading - snapped to whole degrees, which no eye can
    // tell apart - and the unit's positions stay the same, and only the cheap per-cursor scoring runs each frame.
    private GroupReform.Prepared? _reformCache;
    private int _reformCacheDegrees;
    private Position[]? _reformCacheOrigins;

    // Steadying the re-form against the cursor: the direction held while the cursor is near the unit's
    // centre, and the shape shown last frame, which GroupReform keeps unless another is clearly better.
    private const float ReformSteadyRadius = 2f;
    private Float2? _reformHeldTravel;
    private string? _reformPreferred;

    /// <summary>
    /// The direction of travel toward a cursor (<paramref name="tx"/>, <paramref name="tz"/>) from the unit's
    /// centre, steadied: a cursor near the centre makes that direction spin, so inside
    /// <see cref="ReformSteadyRadius"/> the last steady direction holds (<c>held</c> = true), falling back to
    /// the unit's average facing before there is one.
    /// </summary>
    private (Float2 travel, bool held) SteadyTravel(float tx, float tz, IReadOnlyList<Float2> departing)
    {
        if (tx * tx + tz * tz >= ReformSteadyRadius * ReformSteadyRadius)
        {
            float len = MathF.Sqrt(tx * tx + tz * tz);
            var travel = new Float2(tx / len, tz / len);
            _reformHeldTravel = travel;
            return (travel, false);
        }
        return _reformHeldTravel is { } held ? (held, true) : (AverageFacing(departing), false);
    }

    /// <summary>The unit's average facing; the first model's when they cancel out.</summary>
    private static Float2 AverageFacing(IReadOnlyList<Float2> facings)
    {
        float x = 0f, z = 0f;
        foreach (var f in facings) { x += f.X; z += f.Y; }
        float len = MathF.Sqrt(x * x + z * z);
        return len > 1e-3f ? new Float2(x / len, z / len) : facings[0];
    }

    private GroupReform.Prepared? PrepareReform(IReadOnlyList<IModel> models, IReadOnlyList<Position> origins,
        Float2 heading, int heroIndex)
    {
        int degrees = (int)MathF.Round(MathF.Atan2(heading.Y, heading.X) * 180f / MathF.PI);
        if (_reformCache != null && _reformCacheDegrees == degrees && _reformCacheOrigins is { } cached
            && cached.SequenceEqual(origins))
            return _reformCache;

        float radians = degrees * MathF.PI / 180f;
        _reformCache = GroupReform.Prepare(models.Select(m => m.BaseShape).ToList(), origins,
            new Float2(MathF.Cos(radians), MathF.Sin(radians)), heroIndex,
            previous: _reformCacheOrigins is { } prior && prior.SequenceEqual(origins) ? _reformCache : null);
        _reformCacheDegrees = degrees;
        _reformCacheOrigins = origins.ToArray();
        return _reformCache;
    }

    /// <summary>
    /// #399 - the group preview's self-overlap gate. Builds each phantom's start and end POSE and hands
    /// the pairwise rule to <see cref="GroupSelfOverlap"/>; see that class for why the rule exists and
    /// why it is "not worsened" rather than absolute.
    /// </summary>
    private static (Position at, float radiusInches)? MarkGroupSelfOverlaps(
        IReadOnlyList<IModel> models, PathTemplate pt,
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths,
        IReadOnlyList<Position> lastPositions, IReadOnlyList<Position> newPositions,
        IReadOnlyList<Float2> groupFacings, bool[] blocked, ref bool allValid)
    {
        var starts = new GroupSelfOverlap.Pose?[models.Count];
        var ends   = new GroupSelfOverlap.Pose?[models.Count];
        for (int i = 0; i < models.Count; i++)
        {
            if (!models[i].GetIsAlive()) continue;

            // Each phantom's DEPARTING pose - where its base stands right now, at the offset its last
            // committed step was placed with (#282). The same definition departFacings uses above.
            Float2 startFacing = PlannedPose(pt, models[i],
                paths.TryGetValue(models[i], out var committed)
                    ? committed : (IReadOnlyList<Position>)Array.Empty<Position>()).facing;

            starts[i] = new GroupSelfOverlap.Pose(models[i].BaseShape, lastPositions[i], startFacing);
            ends[i]   = new GroupSelfOverlap.Pose(models[i].BaseShape, newPositions[i], groupFacings[i]);
        }

        var anchor = GroupSelfOverlap.Mark(starts, ends, blocked);
        if (anchor != null) allValid = false;
        return anchor;
    }

    private bool GroupPositionBlocked(Position p, IBaseShape shape, Float2 facing, IUnit ownUnit)
    {
        foreach (var unit in _tableState.Units.Objects)
        {
            if (ReferenceEquals(unit, ownUnit)) continue;
            foreach (var m in unit.Models)
            {
                if (!m.GetIsAlive()) continue;
                var mp = m.Position;
                if (mp.x == 0f && mp.z == 0f) continue;
                if (BaseShapeGeometry.AreColliding(shape, p, facing, m.BaseShape, mp, m.Facing)) return true;
            }
        }
        return PlacementUtilities.OverlapsImpassibleTerrain(p, shape, facing, _tableState.Terrain.Objects);
    }

    private void DrawInfoPanel(int screenW, DefineMovementPathRequest request, PathTemplate pt,
        TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>> tcs, List<ITerrain> terrain,
        int dangerousCrossers, bool difficultCrossing, bool difficultStopped,
        IReadOnlySet<IModel> cappedByDifficult, IModel? canvasHoveredModel)
    {
        bool selectedCapped = _selectedModel != null && cappedByDifficult.Contains(_selectedModel);
        float panelW = ResolverPanelLayout.W;   // dock into the right-column resolver panel
        ImGui.SetNextWindowPos(new Vector2(ResolverPanelLayout.X, ResolverPanelLayout.Y), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(ResolverPanelLayout.W, ResolverPanelLayout.H), ImGuiCond.Always);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.10f, 0.10f, 0.15f, 0.92f));
        ImGui.Begin("##MovementPanel",
            ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse |
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoBringToFrontOnFocus);
        ImGui.PopStyleColor();

        string unitName = request.UnitDataBinding.GetValue().Name;
        ImGui.TextUnformatted($"Move: {unitName}");
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.6f, 0.6f, 0.6f, 1f));
        ImGui.TextWrapped(FormatDistanceSummary(request));
        ImGui.PopStyleColor();

        // #162: pinned-target chips (click an enemy on the table to pin its opportunity field).
        _tactical?.DrawPanelSection();

        // #155: live terrain-consequence warnings (ghost-aware, computed in Draw).
        if (dangerousCrossers > 0)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1.00f, 0.40f, 0.35f, 1f));
            // 3.6 (#420): any one crossing model puts the whole unit to the test, and the unit rolls one die
            // per wound it would take to destroy it - so the panel quotes that pool, not a die per crosser.
            // #446: one test per activation - a unit that already tested (it activated standing in Dangerous
            // terrain, or crossed it on an earlier move) rolls nothing for this move, and the panel says so.
            UnitData mover = request.UnitDataBinding.GetValue();
            string crossers = dangerousCrossers == 1 ? "1 model's path crosses" : $"{dangerousCrossers} models' paths cross";
            if (FDG.Rules.Dispatch.DangerousTerrainTestedThisActivation.Has(mover))
            {
                ImGui.TextWrapped($"Dangerous terrain: {crossers} - no test on commit, the unit already took its " +
                    "Dangerous terrain test this activation");
            }
            else
            {
                int dangerDice = mover.GetWoundsToDestroy();
                ImGui.TextWrapped($"Dangerous terrain: {crossers} - the unit rolls {dangerDice} {(dangerDice == 1 ? "die" : "dice")} " +
                    "on commit (wounds to destroy it), each 1 deals 1 wound");
            }
            ImGui.PopStyleColor();
        }
        if (difficultCrossing)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.75f, 0.75f, 0.78f, 1f));
            ImGui.TextWrapped("Difficult terrain: moving through it caps this move at "
                + $"{FormatInches(GameWideConstants.DIFFICULT_TERRAIN_MOVE_CAP_INCHES)}\" total");
            ImGui.PopStyleColor();
        }
        if (difficultStopped)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.75f, 0.75f, 0.78f, 1f));
            ImGui.TextWrapped("Difficult terrain: already moved too far to enter - stopped at the terrain edge");
            ImGui.PopStyleColor();
        }
        // #334: the forced-charge consequence, loudest of the warnings because it is the only one that
        // changes what the player may do NEXT rather than what this move costs. Done stays live - the move is
        // legal (#206), and a unit closing to contact on purpose must not be told it made a mistake.
        // #471: a unit that teleported beyond 3" is Rushing and cannot charge, so for it the same end is not
        // a consequence but a refusal - the note is always up, and the warning says "not allowed" (Done is
        // gated below on the committed path).
        if (request.NoChargeNote != null)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, MoveBandColors.Rush);
            ImGui.TextWrapped(request.NoChargeNote);
            ImGui.PopStyleColor();
        }
        if (_frameForcedMoverCount > 0)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, StandoffTextCol);
            ImGui.TextWrapped(request.NoChargeNote != null
                ? NoChargeStandoffWarning(_frameForcedMoverCount, _frameForcedUnitNames)
                : ForcedChargeWarning(_frameForcedMoverCount, _frameForcedUnitNames,
                    request.UnitDataBinding.GetValue().GetMeleeWeapons().Count > 0));
            ImGui.PopStyleColor();
        }

        bool group = _formationMode.IsGroup;

        ImGui.Spacing();
        if (group)
        {
            float deg = _groupRotation * 180f / MathF.PI;
            deg -= 360f * MathF.Floor((deg + 180f) / 360f); // normalize to (-180, 180]
            string formation = _formationCycle == null
                ? "current"
                : $"{_formationCycle.Label} ({_formationCycle.Index + 1}/{_formationCycle.Count})";
            ImGui.TextUnformatted($"Group move - rotation {deg:0} deg   formation: {formation}");
            // #409: the opt-in, and a word whenever it re-forms the unit so a shape change never looks like a glitch.
            ImGui.Checkbox("Optimize formation for distance", ref _reformToTurn);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Will automatically change the order of models in formation to maximize how far the unit can travel. The unit also turns to face the direction it moves.");
            if (_frameReformName is { } reform)
                ImGui.TextUnformatted($"Turning: re-forming as {reform}");
            ImGui.TextDisabled("Wheel / R / Shift+R: rotate 15 deg   Ctrl+Wheel: formation");
            ImGui.TextDisabled("L-click: place step   R-click: undo   Backspace: back");
        }
        else
        {
            DrawModelRoster(request, pt, cappedByDifficult, canvasHoveredModel);

            if (_selectedModel != null)
            {
                var row = RosterRowFor(request, pt, _selectedModel, selectedCapped);
                string capTag = row.CappedByTerrain ? " (difficult terrain cap)" : string.Empty;
                var color = row.InRush ? RushTextCol : AdvanceTextCol;
                ImGui.PushStyleColor(ImGuiCol.Text, color);
                // #425: a Cumbersome unit never Rushes; moving at all is what costs it the shot.
                string status = request.NoShootAfterMoveRule != null
                    ? (row.Started ? $"advance - cannot shoot ({request.NoShootAfterMoveRule})" : "not moved - may shoot")
                    : (row.InRush ? "RUSH - cannot shoot" : "advance - may shoot");
                ImGui.TextUnformatted($"{ModelRoster.RowDistanceText(row)}{capTag}  ({status})");
                ImGui.PopStyleColor();
            }
            else
            {
                ImGui.TextDisabled("No model selected. Pick one above.");
            }
            DrawSingleModeHints();
        }

        if (ImGui.Button(group ? "Mode: Group (G)" : "Mode: Single (G)"))
            _formationMode.Toggle();
        ImGui.SameLine();
        ImGui.TextDisabled(group ? "whole unit moves together" : "one model at a time");

        ImGui.Checkbox("Stay within Advance (hold Shift to force)", ref _stayInAdvance);
        // #468: only where there is a charge-only band to stay out of - without one Rush IS the full reach.
        // Asked per model (#093): a joined hero can have the band when the rest of the unit does not.
        if (request.UnitDataBinding.GetValue().Models.Any(m =>
                { var (_, rush, charge) = request.BudgetFor(m.ID); return charge > rush + 0.0001f; }))
        {
            ImGui.Checkbox("Stay within Rush (hold Ctrl to force)", ref _stayInRush);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("This unit can charge further than it can Rush. The orange band past Rush range is\n" +
                                 "charge only: a model may end there only if some model of the unit ends within\n" +
                                 $"{GameWideConstants.MELEE_RANGE_INCHES_HORIZONTAL:0.#}\" of an enemy. Tick this to keep moves inside Rush range.");
        }
        ImGui.Checkbox("Show targeting", ref _showTargeting);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Show ranged weapons in range AND with line of sight to each enemy unit (green), how many of your models can charge it (yellow), fire lines from the selected model, and a charge line when the ghost is within melee range. Fire lines turn yellow and dashed when the shot passes through cover (+1 to the target's defense roll). When no enemy model is visible to a weapon, a red blocked-stub with an X marks where the shot would hit a wall. Ranged info hides if the unit has moved too far to shoot.");

        ImGui.Spacing();
        float spacing = ImGui.GetStyle().ItemSpacing.X;
        float pad     = ImGui.GetStyle().WindowPadding.X * 2;
        float fullW   = panelW - pad;                  // one button spanning the panel
        float btnW    = (fullW - spacing) / 2f;        // two buttons per row

        // Facing overrides (#150/#282): each waypoint follows its direction of travel, rotated by the manual
        // offset it was PLACED with (captured by PathTemplate.AddStep) - so Done executes exactly the path
        // the committed markers show, and a late rotation never re-orients them.
        var results = pt.GetResultsAsList(EPathFacingDerivation.TravelDirection);
        var issues = new List<string>();
        if (!ValidateForDone(request, results, out var engineErrors))
            foreach (var e in engineErrors)
            {
                string issue = MovementUtilities.ErrorReasonToString(e.ErrorReasonType);
                if (!issues.Contains(issue)) issues.Add(issue);
            }

        // #471: the one end the engine's ordinary validator allows and a no-charge move may not have. Judged
        // on the COMMITTED path (the warning above follows the cursor), with the engine's own pose builder.
        if (request.NoChargeNote != null && _frameEnemyPoses.Count > 0
            && ForcedChargeUtilities.FindContacts(
                ForcedChargeUtilities.FinalPoses(request.UnitDataBinding.GetValue(), results), _frameEnemyPoses).Count > 0)
        {
            issues.Add($"Ends within {FormatInches(GameWideConstants.ENEMY_STANDOFF_DISTANCE_INCHES)}\" of an enemy - " +
                       "this unit can't charge after teleporting beyond 3\"");
        }

        // #333: who is still standing on the start line, in the roster's own order, so the confirmation
        // names the same "Model N" the greyed rows above do.
        var livingModels = LivingModels(request);
        var unmovedOrdinals = ModelRoster.UnmovedOrdinals(
            livingModels.Select(m => pt.GetTotalDistanceMoved(m)).ToList());

        bool canSubmit = issues.Count == 0;
        // Primary: Done -- larger, accented, commits on click or the Confirm key (gated on a valid move).
        // Muted while the confirmation is up (#333), so the same Enter press cannot both answer the popup
        // and re-press Done behind it.
        bool donePressed = ResolverButtons.Primary("Done",
            new Vector2(fullW, ResolverPanelLayout.OptionRowHeight()),
            enabled: canSubmit && !_donePopupOpen);   // #298
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(canSubmit
                ? $"Commit this move and continue. {ResolverKeybinds.Confirm.Parenthetical}"
                : string.Join("\n", issues));
        if (donePressed)
        {
            // #333: a move that leaves models on the start line is nearly always one the player forgot -
            // single mode moves one model at a time, and the roster is the only place the stragglers show.
            // Deliberate ones exist (screening, a model boxed in), so this asks rather than blocks.
            if (unmovedOrdinals.Count > 0) _donePopupOpen = true;
            else
            {
                Complete(tcs, results);
                ImGui.End();
                return;
            }
        }

        // Back: abandon the move entirely. Distinct from "Skip all", which commits a 0" move and still
        // spends the unit's Move action. Nothing has been mutated yet, so this is always safe here.
        if (request.AllowCancel)
        {
            bool backPressed = ResolverButtons.Deemphasized("Back (Backspace)",
                new Vector2(fullW, ResolverPanelLayout.ActionRowHeight()));
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Cancel the move and pick a different action. The unit keeps its move.");
            if (backPressed)
            {
                CompleteCancelled(tcs);
                ImGui.End();
                return;
            }
        }

        // Secondary row: Skip (de-emphasized) + Auto-advance.
        bool skipPressed = ResolverButtons.Deemphasized("Skip all",
            new Vector2(btnW, ResolverPanelLayout.ActionRowHeight()));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Don't move the unit. Every model stays in place.");
        if (skipPressed)
        {
            pt.ClearAllSteps();
            Complete(tcs, pt.GetResultsAsList());
            ImGui.End();
            return;
        }

        ImGui.SameLine();
        // The straight-line auto-advance knows nothing of impassible terrain, other units in the way or the
        // table edge, so it goes through the same gate as Done; when the engine would refuse it the button is
        // disabled (submitting it used to end the game) and the tooltip says why.
        var autoMove = AutoAdvance(request);
        bool autoValid = ValidateForDone(request, autoMove, out var autoErrors);
        ImGui.BeginDisabled(!autoValid);
        bool autoPressed = ImGui.Button("Auto-advance",
            new Vector2(btnW, ResolverPanelLayout.ActionRowHeight()));
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(autoValid
                ? "Move the whole unit toward the nearest enemy, stopping ~1\" short. Stays within Advance distance so the unit can still shoot."
                : "Auto-advance can't move this unit from here: " + MovementUtilities.DescribeErrors(autoErrors) + ".");
        if (autoPressed && autoValid)
        {
            Complete(tcs, autoMove);
            ImGui.End();
            return;
        }

        // Destructive: Clear -- set apart below a separator, red-tinted.
        ImGui.Separator();
        bool clearPressed = ResolverButtons.Destructive(group ? "Clear all" : "Clear selected",
            new Vector2(fullW, ResolverPanelLayout.ActionRowHeight()));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(group
                ? "Remove all waypoints from every model in the unit."
                : "Remove all waypoints from the currently selected model.");
        if (clearPressed)
        {
            if (group) pt.ClearAllSteps();
            else if (_selectedModel != null) pt.ClearModelSteps(_selectedModel);
        }

        if (DrawDoneConfirmation(request, pt, unmovedOrdinals, livingModels.Count, tcs))
        {
            ImGui.End();
            return;
        }

        ImGui.End();
    }

    /// <summary>
    /// #333: the "models are still on the start line" confirmation. Two shapes, because the two mistakes
    /// are different: leaving SOME models behind costs their move for the activation and is usually a
    /// forgotten model, while leaving them ALL behind spends the unit's Move action on nothing at all — and
    /// that one is worth saying out loud, since Back (not Done) is what keeps the action. Names the models
    /// rather than asking an abstract "are you sure?", the same way #319's Done-shooting popup names the
    /// weapons. Returns true when the resolver has completed (the caller must stop drawing the panel).
    ///
    /// <para>Mouse-only, like #319's: the Confirm key is muted while this is up, so a player who commits by
    /// keyboard cannot blow straight through the question they were just asked.</para>
    /// </summary>
    private bool DrawDoneConfirmation(DefineMovementPathRequest request, PathTemplate pt,
        List<int> unmovedOrdinals, int livingCount,
        TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>> tcs)
    {
        if (!_donePopupOpen) return false;

        // Keep the modal request alive across frames (OpenPopup is consumed by the first BeginPopupModal).
        if (!ImGui.IsPopupOpen(DonePopupTitle)) ImGui.OpenPopup(DonePopupTitle);
        var center = ImGui.GetMainViewport().GetCenter();
        ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal(DonePopupTitle, ImGuiWindowFlags.AlwaysAutoResize)) return false;

        string unitName = request.UnitDataBinding.GetValue().Name;
        bool nobodyMoved = unmovedOrdinals.Count >= livingCount;

        if (nobodyMoved)
        {
            ImGui.TextWrapped($"No model in {unitName} has moved.");
        }
        else
        {
            ImGui.TextWrapped($"{unmovedOrdinals.Count} of {livingCount} models in {unitName} "
                + $"{(unmovedOrdinals.Count == 1 ? "has" : "have")} not moved:");
            foreach (int ordinal in unmovedOrdinals)
                ImGui.BulletText($"Model {ordinal}");
        }

        ImGui.Spacing();
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.85f, 0.75f, 0.30f, 1f));
        ImGui.TextWrapped(nobodyMoved
            ? "Finishing now spends the unit's Move action and leaves it exactly where it stands."
            : "Finishing now leaves them where they stand for the rest of this activation.");
        ImGui.PopStyleColor();

        if (nobodyMoved)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.45f, 0.80f, 0.45f, 1f));
            ImGui.TextWrapped(request.AllowCancel
                ? "The unit will not count as having moved this round. To keep the Move action itself, "
                  + "close this and use Back instead."
                : "The unit will not count as having moved this round.");
            ImGui.PopStyleColor();
        }

        ImGui.Spacing();
        float confirmH = ResolverPanelLayout.OptionRowHeight();
        // #399: sized from the labels, not a hard-coded 160f - the app scales its font for the display,
        // so "Finish the move" outgrew the box it was given.
        var confirmSize = new Vector2(
            ResolverPanelLayout.ConfirmButtonWidth(FinishMoveLabel, KeepMovingLabel), confirmH);
        if (ImGui.Button(FinishMoveLabel, confirmSize))
        {
            ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
            // Rebuilt here rather than captured at the click: the popup can stand for many frames, and the
            // committed path is the one thing that must be read at the instant it is submitted.
            Complete(tcs, pt.GetResultsAsList(EPathFacingDerivation.TravelDirection));
            return true;
        }
        ImGui.SameLine();
        if (ImGui.Button(KeepMovingLabel, confirmSize))
        {
            ImGui.CloseCurrentPopup();
            _donePopupOpen = false;
        }
        ImGui.EndPopup();
        return false;
    }

    /// <summary>#326: this model's roster numbers — how far it has gone against its OWN budget (#093: a
    /// joined hero with Fast has a bigger one than its unitmates), difficult-terrain cap included.</summary>
    private static ModelRosterRow RosterRowFor(DefineMovementPathRequest request, PathTemplate pt,
        IModel model, bool capped, int ordinal = 0)
    {
        var (advance, _, maxDist) = request.BudgetFor(model.ID);
        // #425 Cumbersome: any move forfeits the shot, so the "can still shoot" threshold is 0", not the Advance.
        float shootThreshold = request.NoShootAfterMoveRule != null ? 0f : advance;
        return ModelRoster.BuildRow(ordinal, pt.GetTotalDistanceMoved(model), shootThreshold, maxDist, capped);
    }

    /// <summary>
    /// #326: the unit's models as a scrolling list — the panel-side half of the canvas-plus-object-list
    /// pattern. Click a row to select that model; the row the pointer is on lights the model up on the
    /// table, and a model hovered on the table lights its row up here and scrolls it back into view (#286 —
    /// a highlight the player cannot see is not a connection). The distance column doubles as the checklist
    /// of who has and hasn't been dealt with, which is the actual loop of a single-model move.
    ///
    /// <para>The list is sized by <see cref="ModelRoster"/>, which costs the footer FIRST (#288): a unit big
    /// enough to overflow the roster is precisely the one whose roster must not push Done off the bottom.</para>
    /// </summary>
    private void DrawModelRoster(DefineMovementPathRequest request, PathTemplate pt,
        IReadOnlySet<IModel> cappedByDifficult, IModel? canvasHoveredModel)
    {
        var models = LivingModels(request);
        if (models.Count == 0) return;

        var style       = ImGui.GetStyle();
        float lineH     = ImGui.GetTextLineHeight();
        float rowH      = ModelRoster.RowHeight(lineH);
        float footerH   = ModelRoster.FooterHeight(style.ItemSpacing.Y, lineH, ImGui.GetFrameHeight(),
            request.AllowCancel);
        float rosterH   = ModelRoster.RosterHeight(ImGui.GetContentRegionAvail().Y - lineH - style.ItemSpacing.Y,
            footerH, lineH, models.Count);

        ImGui.TextDisabled($"Models ({models.Count})");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"Pick the model to move: click a row, press {ResolverHotkeys.CycleHint}, "
                + "or click the model itself on the table.");

        ImGui.BeginChild("##MoveRoster", new Vector2(0f, rosterH), ImGuiChildFlags.Borders);
        var dl = ImGui.GetWindowDrawList();
        for (int i = 0; i < models.Count; i++)
        {
            IModel model  = models[i];
            bool selected = ReferenceEquals(model, _selectedModel);
            var row       = RosterRowFor(request, pt, model, cappedByDifficult.Contains(model), i + 1);

            float avail    = ImGui.GetContentRegionAvail().X;
            float rowY     = ImGui.GetCursorPosY();     // content coords, matching GetScrollY's space
            Vector2 origin = ImGui.GetCursorScreenPos();

            if (ReferenceEquals(model, canvasHoveredModel))
                ScrollRowIntoView(rowY, rowH);

            ImGui.PushID(i);
            if (ImGui.Selectable("##rosterRow", selected, ImGuiSelectableFlags.None, new Vector2(avail, rowH)))
                _selectedModel = model;
            if (ImGui.IsItemHovered()) _panelHoveredModel = model;
            ImGui.PopID();

            // The table -> list direction. The Selectable's own hover styling only fires for the pointer
            // being over IT, so a model hovered out on the table gets its row painted here instead.
            if (ReferenceEquals(model, canvasHoveredModel))
            {
                Vector2 rowMax = origin + new Vector2(avail, rowH);
                dl.AddRectFilled(origin, rowMax, RosterHighlightBg, 3f);
                dl.AddRect(origin, rowMax, RosterHighlightLine, 3f, ImDrawFlags.None, 1.5f);
            }

            // Overlay text: "Model N" left, distance right-aligned so the column scans vertically. A model
            // that has not moved yet is greyed - the difference between "done" and "still to do" is the one
            // thing this list exists to make obvious.
            string name = ModelRoster.RowNameText(row.Ordinal, selected);
            string dist = ModelRoster.RowDistanceText(row);
            uint nameCol = ImGui.GetColorU32(ImGuiCol.Text);
            uint distCol = !row.Started
                ? ImGui.GetColorU32(ImGuiCol.TextDisabled)
                : ImGui.ColorConvertFloat4ToU32(row.InRush ? RushTextCol : AdvanceTextCol);
            float ty = origin.Y + (rowH - lineH) * 0.5f;
            dl.AddText(new Vector2(origin.X + 4f, ty), nameCol, name);
            dl.AddText(new Vector2(origin.X + avail - ImGui.CalcTextSize(dist).X - 6f, ty), distCol, dist);
        }
        ImGui.EndChild();
    }

    /// <summary>Scrolls the roster so a row at <paramref name="rowY"/> (content coordinates) is fully
    /// visible, and does nothing when it already is — so it never fights a deliberate scroll. Mirrors
    /// <see cref="GuiAssignWoundsResolver"/>'s.</summary>
    private static void ScrollRowIntoView(float rowY, float rowHeight)
    {
        float scroll = ImGui.GetScrollY();
        float viewH  = ImGui.GetWindowHeight();
        if (rowY < scroll) ImGui.SetScrollY(rowY);
        else if (rowY + rowHeight > scroll + viewH) ImGui.SetScrollY(rowY + rowHeight - viewH);
    }

    /// <summary>
    /// Draws up to three remaining-range rings around the selected model's current path
    /// endpoint. The Rush ring is suppressed when Rush equals Charge — keeping the visual
    /// identical to before the Rush/Charge split.
    /// </summary>
    private void DrawRangeRings(ImDrawListPtr dl, PathTemplate pt,
        float maxAdvance, float maxRush, float maxCharge, bool hasChargeBand)
    {
        if (_selectedModel == null) return;

        float totalSoFar = pt.GetTotalDistanceMoved(_selectedModel);
        var anchor = pt.GetModelLastPathPosition(_selectedModel);
        var (ax, ay) = InchesToPixel(anchor.x, anchor.z);
        var center = new Vector2(ax, ay);

        DrawRingIfRemaining(dl, center, maxAdvance - totalSoFar,            AdvanceRingCol);
        if (hasChargeBand)
            DrawRingIfRemaining(dl, center, maxRush - totalSoFar,           RushRingCol);
        DrawRingIfRemaining(dl, center, maxCharge - totalSoFar,             ChargeRingCol);
    }

    private void DrawRingIfRemaining(ImDrawListPtr dl, Vector2 center, float remainingInches, uint color)
    {
        if (remainingInches > 0.01f)
            dl.AddCircle(center, remainingInches * _scale, color, 64, 1.5f);
    }

    /// <summary>
    /// Classifies a cumulative move distance into a band. When Charge equals Rush, the
    /// Rush band is suppressed and post-Advance distance maps directly to Charge — keeping
    /// the visual identical to before the Rush/Charge split.
    /// </summary>
    private static MoveBand ClassifyBand(float cumDistance, float maxAdvance, float maxRush, bool hasChargeBand)
    {
        const float Epsilon = 0.0001f;
        if (cumDistance + Epsilon < maxAdvance) return MoveBand.Advance;
        if (hasChargeBand && cumDistance + Epsilon < maxRush) return MoveBand.Rush;
        return MoveBand.Charge;
    }

    private static uint LineColorFor(MoveBand band) => band switch
    {
        MoveBand.Advance => AdvanceColor,
        MoveBand.Rush    => RushColor,
        _                => ChargeColor,
    };

    private static uint FillColorFor(MoveBand band) => band switch
    {
        MoveBand.Advance => AdvanceFill,
        MoveBand.Rush    => RushFill,
        _                => ChargeFill,
    };

    private static string FormatDistanceSummary(DefineMovementPathRequest request)
    {
        // #425 Cumbersome: Advance only, and the move forfeits the shot - name the rule instead of a "rush up to"
        // figure that equals the Advance.
        if (request.AdvanceOnlyRule != null)
        {
            string only = $"advance up to {FormatInches(request.MaxAdvanceDistance)}\" - no Rush ({request.AdvanceOnlyRule})";
            return request.NoShootAfterMoveRule != null ? only + ", no shooting after moving" : only;
        }
        string s = $"advance up to {FormatInches(request.MaxAdvanceDistance)}\"   rush up to {FormatInches(request.MaxRushDistance)}\"";
        if (request.MaxDistanceInches > request.MaxRushDistance + 0.0001f)
            s += $"   charge up to {FormatInches(request.MaxDistanceInches)}\"";
        return s;
    }

    // #155: the terrain checks take ModelMoveEntry (binding + waypoints), but the path template keys by
    // IModel - map back to each model's binding via the unit.
    private static Dictionary<IModel, DataBinding<ModelData>> BuildBindingMap(DefineMovementPathRequest request)
    {
        var map = new Dictionary<IModel, DataBinding<ModelData>>();
        foreach (var mb in request.UnitDataBinding.GetValue().ModelBindings)
            if (mb.GetValue() is IModel m)
                map[m] = mb;
        return map;
    }

    /// <summary>Warning badge (red triangle + '!') beside a model whose path crosses Dangerous terrain
    /// (#155) - offset up-right of the path's end position so it doesn't cover the ghost base.</summary>
    private void DrawDangerBadge(ImDrawListPtr dl, Position pathEnd, float baseRadiusInches)
    {
        var (px, py) = InchesToPixel(pathEnd.x, pathEnd.z);
        float off = baseRadiusInches * _scale * 0.7071f;
        var center = new Vector2(px + off + 12f, py - off - 12f);
        const float s = 14f; // #155: twice the original 7px
        var a = new Vector2(center.X, center.Y - s);
        var b = new Vector2(center.X - s, center.Y + s * 0.9f);
        var c = new Vector2(center.X + s, center.Y + s * 0.9f);
        dl.AddTriangleFilled(a, b, c, DangerBadgeFill);
        dl.AddTriangle(a, b, c, DangerBadgeOutline, 2f);
        // Larger '!' scaled to the badge (default font drawn at ~1.7x).
        ImFontPtr font = ImGui.GetFont();
        float fontSize = ImGui.GetFontSize() * 1.7f;
        var t = font.CalcTextSizeA(fontSize, float.MaxValue, 0f, "!");
        dl.AddText(font, fontSize, new Vector2(center.X - t.X * 0.5f, center.Y - t.Y * 0.5f + 3f), DangerBadgeTextCol, "!");
    }

    // #155: keeps the enemy-clamped ghost a hair short of exact base contact so the separate overlap test
    // (which fires on a negative surface gap) stays clear at the clamped endpoint.
    private const float EnemyClampMargin = 0.02f;

    /// <summary>Shrinks <paramref name="allowed"/> so the moving base, sliding from <paramref name="anchor"/>
    /// along (dirX,dirZ), stops just short of first contact with any ENEMY unit's live model (#155) - the
    /// distance-limit analogue of the difficult-terrain clamp, for "can't move through an enemy unit".
    /// #212: FRIENDLY units are NOT clamped - a unit may pass THROUGH friendlies (it's only stopped from
    /// ENDING on them, by WouldOverlapAnyModel), mirroring the engine rule (#205). Own-unit models are
    /// ignored too (their spacing is cohesion/overlap); reaching contact still leaves a charger inside melee
    /// range, so this doesn't block charges.</summary>
    /// <summary>
    /// How far the ghost may slide from <paramref name="anchor"/> before its base would touch an enemy's.
    ///
    /// #341: a leg's ROTATION is not validated - the base turns from the attitude it is standing at
    /// (<paramref name="departFacing"/>) to the one being placed (<paramref name="arriveFacing"/>) somewhere
    /// along the way - so the ghost may travel as far as EITHER attitude allows. Measuring only the live
    /// attitude froze a rotated ghost where it stood: the turn it had not made yet was measured against the
    /// ground it was still on, and a model beside an enemy base could not be turned at all. The engine gate
    /// applies the same either-attitude rule, so this can never propose further than the gate accepts.
    /// </summary>
    private float EnemyClampTravel(Position anchor, float dirX, float dirZ, float allowed,
        IModel movingModel, Float2 departFacing, Float2 arriveFacing, DefineMovementPathRequest request)
    {
        // The arriving attitude first: it is the one the ghost draws, and when it is unobstructed (the common
        // case) the second pass never runs.
        float limited = EnemyClampTravelAt(anchor, dirX, dirZ, allowed, movingModel, arriveFacing, request);
        if (limited >= allowed || FacingsEqual(departFacing, arriveFacing)) return limited;

        return MathF.Max(limited,
            EnemyClampTravelAt(anchor, dirX, dirZ, allowed, movingModel, departFacing, request));
    }

    private float EnemyClampTravelAt(Position anchor, float dirX, float dirZ, float allowed,
        IModel movingModel, Float2 facing, DefineMovementPathRequest request)
    {
        var start = new Float2(anchor.x, anchor.z);
        var end   = new Float2(anchor.x + dirX * allowed, anchor.z + dirZ * allowed);
        IUnit ownUnit = request.UnitDataBinding.GetValue();
        float limited = allowed;

        foreach (var unit in _tableState.Units.Objects)
        {
            if (ReferenceEquals(unit, ownUnit)) continue;
            if (!IsEnemyUnit(unit, request)) continue; // #212: pass through friendlies freely
            foreach (var m in unit.Models)
            {
                if (!m.GetIsAlive()) continue;
                var mp = m.Position;
                if (mp.x == 0f && mp.z == 0f) continue; // unplaced (reserve) model
                float t = BaseShapeGeometry.MaxTravelBeforeBaseCollision(
                    movingModel.BaseShape, start, end, facing, m.BaseShape, mp, m.Facing);
                if (t < limited) limited = t;
            }
        }
        if (limited < allowed) limited = MathF.Max(0f, limited - EnemyClampMargin);
        return limited;
    }

    // #212: team-based enemy test, matching the engine's GetEnemyModelFootprints. Friendlies (own unit +
    // allies) are not enemies - the mover passes through them, is only stopped from ENDING on them, and
    // gets no can-hit / can-charge indicators drawn on them (#313). The rule lives in TeamAwareness so
    // every resolver answers it the same way; this stays as a one-arg shorthand for the many call sites.
    /// <summary>
    /// #458: the Done gate - the same validator, inputs and coherency rule the engine applies to this reply
    /// (DefinePathStage for a main move, MovementExecutor.ValidateMove for a triggered one - both lenient
    /// per #159), so a move this panel accepts is never rejected downstream. It used to drop the engine's
    /// coherency errors and substitute a hand-mirrored STRICT check that measured every base at its
    /// RESTING facing, while the engine measures each base at the facing the move leaves it at (#312) - a
    /// rectangular base turned by its travel direction could pass here and be rejected there. #212: the
    /// friendlies are passed too - they may be moved THROUGH but not ENDED on (#205).
    /// </summary>
    internal bool ValidateForDone(DefineMovementPathRequest request, List<ModelMoveEntry> results,
        out List<ReasonForInvalidMove> errors)
        => MovementUtilities.ValidatePaths(results,
            // #093: each model against its OWN budget, as the authoritative stage does.
            entry => { var (_, rush, maxDist) = request.BudgetFor(entry.Model.GetValue().ID);
                       return new ModelMoveBudget(rush, maxDist); },
            GetEnemyFootprintsForRequest(request), request.CanMoveThroughEnemies, request.IgnoresDifficultTerrain,
            request.IgnoresImpassibleTerrain, _tableState.Terrain.Objects, out errors,
            GetFriendlyFootprintsForRequest(request), lenientCoherency: true);

    private bool IsEnemyUnit(IUnit unit, DefineMovementPathRequest request)
        => TeamAwareness.IsEnemyUnit(_tableState, request.TargetPlayerID, unit);

    // #212: friendly model footprints (allies + any other same-team unit, but NOT the moving unit) for the
    // end-on-friendly gate. Reuses EnemyModelFootprint purely as a base-footprint carrier, matching the
    // engine's MovementUtilities.GetFriendlyModelFootprints. The moving unit's own spacing is cohesion/overlap.
    private List<EnemyModelFootprint> GetFriendlyFootprintsForRequest(DefineMovementPathRequest request)
    {
        var footprints = new List<EnemyModelFootprint>();
        IUnit ownUnit = request.UnitDataBinding.GetValue();
        int unitKey = 0;
        foreach (var u in _tableState.Units.Objects)
        {
            if (ReferenceEquals(u, ownUnit)) continue;
            if (IsEnemyUnit(u, request)) continue;
            bool anyLiving = false;
            foreach (var m in u.Models)
                if (m.GetIsAlive() && (m.Position.x != 0f || m.Position.z != 0f))
                {
                    footprints.Add(new EnemyModelFootprint(m.Position, m.BaseRadiusInches, unitKey, false, m.BaseShape, m.Facing));
                    anyLiving = true;
                }
            if (anyLiving) unitKey++;
        }
        return footprints;
    }

    private List<EnemyModelFootprint> GetEnemyFootprintsForRequest(DefineMovementPathRequest request)
    {
        var footprints = new List<EnemyModelFootprint>();
        int unitKey = 0;
        foreach (var u in _tableState.Units.Objects)
        {
            if (!IsEnemyUnit(u, request)) continue; // #212: allied units aren't pass-through blockers
            bool uncontactable = FDG.Rules.Dispatch.AircraftRules.IsAircraft(u); // #029
            bool anyLiving = false;
            foreach (var m in u.Models)
                if (m.GetIsAlive())
                {
                        footprints.Add(new EnemyModelFootprint(m.Position, m.BaseRadiusInches, unitKey, uncontactable, m.BaseShape, m.Facing));
                    anyLiving = true;
                }
            if (anyLiving) unitKey++;
        }
        return footprints;
    }

    // ---- #334: the forced-charge standoff band ------------------------------------------------------
    //
    // The rule itself lives in the engine (ForcedChargeUtilities), shared with the ChooseActionStage gate
    // this is previewing, so the band drawn here and the Pass that gets greyed out later cannot disagree.
    // Everything below is about WHICH poses to feed it and WHERE to draw the answer.

    /// <summary>
    /// Rebuilds the frame's enemy poses and decides which of them get a band drawn. Called once at the top of
    /// the canvas pass, before anything reads the results.
    ///
    /// Only enemies the unit could actually CLOSE WITH this activation get a band: the point is to show the
    /// boundary the player is about to walk into, and a band around an enemy forty inches away is noise
    /// around a decision that cannot be made. Reach is measured per model from where its ghost currently
    /// stands, against its own remaining hard-cap budget (#093), plus the band's own width - so the far edge
    /// of a drawn band is always somewhere the unit could really reach.
    ///
    /// Reserve units are skipped for the same reason the engine skips them (#263): their models sit at the
    /// origin, and a band around the table corner is a lie.
    /// </summary>
    private void RebuildStandoffBands(DefineMovementPathRequest request, PathTemplate pt,
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths)
    {
        _frameEnemyPoses.Clear();
        _frameEnemyUnits.Clear();
        _frameBandEnemies.Clear();
        _frameContactedEnemies.Clear();
        _frameForcedLinks.Clear();
        _frameForcedUnitNames.Clear();
        _frameForcedMoverCount = 0;

        foreach (IUnit u in _tableState.Units.Objects)
        {
            if (!IsEnemyUnit(u, request) || !u.GetIsOnBattlefield()) continue;
            foreach (IModel m in u.Models)
            {
                if (!m.GetIsAlive()) continue;
                _frameEnemyPoses.Add(new ForcedChargeUtilities.StandoffPose(m.Position, m.BaseShape, m.Facing));
                _frameEnemyUnits.Add(u);
            }
        }
        if (_frameEnemyPoses.Count == 0) return;

        for (int e = 0; e < _frameEnemyPoses.Count; e++)
        {
            foreach (var kvp in paths)
            {
                IModel m = kvp.Key;
                var (_, at, facing) = PlannedPose(pt, m, kvp.Value);
                float remaining = MathF.Max(0f,
                    request.BudgetFor(m.ID).maxDistance - pt.GetTotalDistanceMoved(m));
                float gap = ForcedChargeUtilities.Gap(
                    new ForcedChargeUtilities.StandoffPose(at, m.BaseShape, facing), _frameEnemyPoses[e]);
                if (gap <= remaining + GameWideConstants.ENEMY_STANDOFF_DISTANCE_INCHES)
                {
                    _frameBandEnemies.Add(e);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Measures the move as currently planned against the band and records what the panel and the highlight
    /// pass need. <paramref name="pending"/> carries the live ghost (single mode) or every phantom (group
    /// mode), so the answer tracks the mouse rather than only the committed waypoints.
    ///
    /// Poses, not just positions: a rectangular base measures by its true oriented footprint (#150), and the
    /// facing a model ends on can change the gap by the whole width-vs-length spread of its base (#312).
    /// </summary>
    private void MeasureStandoffContacts(DefineMovementPathRequest request, PathTemplate pt,
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths,
        IReadOnlyDictionary<IModel, Position>? pending)
    {
        if (_frameEnemyPoses.Count == 0) return;

        var movers = new List<ForcedChargeUtilities.StandoffPose>(paths.Count);
        var moverModels = new List<IModel>(paths.Count);
        foreach (var kvp in paths)
        {
            IModel m = kvp.Key;
            var (_, at, facing) = PlannedPose(pt, m, kvp.Value);
            if (pending != null && pending.TryGetValue(m, out Position ghost))
            {
                Position from = kvp.Value.Count > 0 ? kvp.Value[^1] : m.Position;
                facing = _formationMode.IsGroup && _groupGhostFacings?.TryGetValue(m, out Float2 gf) == true
                    ? gf : RotateFloat2(TravelFacing(from, ghost, m.Facing), LiveFacingOffset(m));
                at = ghost;
            }
            movers.Add(new ForcedChargeUtilities.StandoffPose(at, m.BaseShape, facing));
            moverModels.Add(m);
        }

        var contacts = ForcedChargeUtilities.FindContacts(movers, _frameEnemyPoses);
        var contactedMovers = new HashSet<IModel>();
        foreach (var c in contacts)
        {
            contactedMovers.Add(moverModels[c.MoverIndex]);
            _frameContactedEnemies.Add(c.EnemyIndex);
            _frameForcedLinks.Add((movers[c.MoverIndex].Centre, _frameEnemyPoses[c.EnemyIndex].Centre));
            string name = _frameEnemyUnits[c.EnemyIndex].Name;
            if (!_frameForcedUnitNames.Contains(name)) _frameForcedUnitNames.Add(name);
        }
        _frameForcedMoverCount = contactedMovers.Count;
    }

    // #341: a model's DEPARTING attitude - where its base stands right now, at the offset its last committed
    // step was placed with.
    private static Float2 DepartingFacing(PathTemplate pt, IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths,
        IModel model) =>
        PlannedPose(pt, model, paths.TryGetValue(model, out var committed)
            ? committed : (IReadOnlyList<Position>)Array.Empty<Position>()).facing;

    // The rotation the player is holding right now, which shapes the LIVE ghost only - committed waypoints
    // keep the offset they were placed with (#282). Group mode rotates the whole unit as one.
    private float LiveFacingOffset(IModel model) =>
        _formationMode.IsGroup ? _groupFacingAngle : _manualOffsets.GetValueOrDefault(model);

    /// <summary>True when this single pose sits inside some enemy's band - the cheap check the live ghost
    /// uses to tint itself in the same frame it is drawn, before the full contact pass has run.</summary>
    private bool IsInsideStandoffBand(Position at, IBaseShape shape, Float2 facing)
    {
        var pose = new ForcedChargeUtilities.StandoffPose(at, shape, facing);
        foreach (var enemy in _frameEnemyPoses)
            if (ForcedChargeUtilities.IsInsideStandoff(ForcedChargeUtilities.Gap(pose, enemy))) return true;
        return false;
    }

    /// <summary>The faint pass: every reachable enemy's band, drawn under the paths and ghosts so it reads as
    /// ground marking rather than as another thing on top of the models.</summary>
    private void DrawStandoffBands(ImDrawListPtr dl)
    {
        foreach (int e in _frameBandEnemies)
        {
            var pose = _frameEnemyPoses[e];
            var (px, py) = InchesToPixel(pose.Centre.x, pose.Centre.z);
            ModelBaseRenderer.DrawBandOutlineImGui(dl, pose.BaseShape, new Vector2(px, py), _scale,
                GameWideConstants.ENEMY_STANDOFF_DISTANCE_INCHES, StandoffBandCol, StandoffBandThickness,
                pose.Facing);
        }
    }

    /// <summary>The hot pass: the bands the planned move actually violates, redrawn bright and thick over the
    /// faint ones, with a link from each offending model to the enemy that traps it. Drawn last so it sits on
    /// top of the ghosts it is talking about.</summary>
    private void DrawStandoffContacts(ImDrawListPtr dl)
    {
        foreach ((Position from, Position to) in _frameForcedLinks)
        {
            var (fx, fy) = InchesToPixel(from.x, from.z);
            var (tx, ty) = InchesToPixel(to.x, to.z);
            dl.AddLine(new Vector2(fx, fy), new Vector2(tx, ty), StandoffLinkCol, 2f);
        }
        foreach (int e in _frameContactedEnemies)
        {
            var pose = _frameEnemyPoses[e];
            var (px, py) = InchesToPixel(pose.Centre.x, pose.Centre.z);
            ModelBaseRenderer.DrawBandOutlineImGui(dl, pose.BaseShape, new Vector2(px, py), _scale,
                GameWideConstants.ENEMY_STANDOFF_DISTANCE_INCHES, StandoffBandHotCol, StandoffBandHotThickness,
                pose.Facing);
        }
    }

    /// <summary>
    /// The panel line, in the same slot and voice as the terrain-consequence warnings (#155). Names the enemy,
    /// because "an enemy" is not enough to find on a crowded table, and names the consequence in the
    /// vocabulary of the menu it will appear in ("cannot Pass").
    ///
    /// <paramref name="hasMeleeWeapons"/> is the difference between a warning and a trap. Pass is gated by
    /// proximity alone, but Charge needs a melee weapon (<c>ChooseActionStage.GetCanCharge</c>) - so a
    /// rifle-only unit that ends inside the band can neither Pass nor Charge and falls through to the engine's
    /// zero-options fallback. Saying "it must Charge" there would be flatly untrue, and the true version is
    /// the more useful warning of the two.
    /// </summary>
    /// <summary>#471: the same contact, for a unit that may not charge (it teleported beyond 3", a Rush):
    /// not a consequence to accept but an end the stage refuses.</summary>
    internal static string NoChargeStandoffWarning(int moverCount, IReadOnlyList<string> enemyUnitNames)
    {
        string models = moverCount == 1 ? "1 model ends" : $"{moverCount} models end";
        string who = enemyUnitNames.Count == 0 ? "an enemy" : string.Join(", ", enemyUnitNames);
        return $"NOT ALLOWED: {models} within "
             + $"{FormatInches(GameWideConstants.ENEMY_STANDOFF_DISTANCE_INCHES)}\" of {who}"
             + " - this unit teleported beyond 3\" and can't charge.";
    }

    internal static string ForcedChargeWarning(int moverCount, IReadOnlyList<string> enemyUnitNames,
        bool hasMeleeWeapons)
    {
        string models = moverCount == 1 ? "1 model ends" : $"{moverCount} models end";
        string who = enemyUnitNames.Count == 0
            ? "an enemy"
            : string.Join(", ", enemyUnitNames);
        string consequence = hasMeleeWeapons
            ? " - this unit cannot Pass, it must Charge."
            : " - this unit cannot Pass, and has no melee weapon to Charge with.";
        return $"FORCED CHARGE: {models} within "
             + $"{FormatInches(GameWideConstants.ENEMY_STANDOFF_DISTANCE_INCHES)}\" of {who}"
             + consequence;
    }

    /// <summary>The "show me why" overlay for an impassible-flagged path: washes the offending terrain
    /// piece red, draws the model's oriented footprint at the point of first contact, and thickens the
    /// colliding segment. Without this the red flag is inexplicable whenever the collision isn't under the
    /// node being placed - a pivot at an earlier waypoint or the manual rotation offset (which re-orients
    /// the WHOLE committed path) can make a segment the player already placed collide.</summary>
    private void DrawImpassibleCrossing(ImDrawListPtr dl, MovementUtilities.TerrainCrossing crossing,
        IBaseShape baseShape)
    {
        ZoneRenderer.DrawFilled(crossing.Piece.Shape, dl, _scale, _originX, _originY, _tableH,
            CrossingZoneFill, CrossingZoneOutline);

        var (sx, sy) = InchesToPixel(crossing.SegmentStart.X, crossing.SegmentStart.Y);
        var (ex, ey) = InchesToPixel(crossing.SegmentEnd.X, crossing.SegmentEnd.Y);
        dl.AddLine(new Vector2(sx, sy), new Vector2(ex, ey), CrossingZoneOutline, 3.5f);

        var (cx, cy) = InchesToPixel(crossing.ContactCentre.X, crossing.ContactCentre.Y);
        ModelBaseRenderer.DrawFilledImGui(dl, baseShape, new Vector2(cx, cy), _scale,
            CrossingFootprintFill, CrossingZoneOutline, 2.5f, crossing.Facing);

        // #317: name the rule, the same way a difficult-terrain shortfall does. Once per frame only - in group
        // mode every phantom of a blocked step reports its own crossing, and a label per model would stack the
        // same two lines over the whole formation. The first crossing is the one whose footprint reads clearest.
        if (!_frameImpassibleLabelDrawn)
        {
            _frameImpassibleLabelDrawn = true;
            DrawTerrainReasonLabel(dl, new Position(crossing.ContactCentre.X, crossing.ContactCentre.Y),
                baseShape.CircumscribedRadiusInches, ImpassibleBlockLabel.HEADER, ImpassibleBlockLabel.DETAIL,
                ImpassibleTextCol);
        }
    }

    private bool WouldOverlapAnyModel(Position ghostPos, Float2 ghostFacing, IModel ghostModel,
        DefineMovementPathRequest request, PathTemplate pt,
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths)
    {
        var ownUnit = request.UnitDataBinding.GetValue();
        foreach (var unit in _tableState.Units.Objects)
        {
            bool isOwnUnit = unit == ownUnit;
            foreach (var m in unit.Models)
            {
                if (!m.GetIsAlive()) continue;
                if (ReferenceEquals(m, ghostModel)) continue;

                // Same-unit models follow their planned path's end - POSE, not just position (#399).
                // Taking the position from the plan but the facing from the model's resting attitude
                // measured a base that does not exist anywhere: a unitmate that already turned to
                // follow its own travel presents a different footprint, which is the whole difference
                // for a rectangular base. Others stay where they are, resting facing and all.
                Position p = m.Position;
                Float2 facing = m.Facing;
                if (isOwnUnit && paths.TryGetValue(m, out var path) && path.Count > 0)
                    (_, p, facing) = PlannedPose(pt, m, path);

                // True oriented footprints (#150), not a bounding circle.
                if (BaseShapeGeometry.AreColliding(ghostModel.BaseShape, ghostPos, ghostFacing, m.BaseShape, p, facing))
                    return true;
            }
        }
        return false;
    }

    private static List<(IModel model, Position pos)> BuildFinalPositions(
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths,
        IModel? ghostModel, Position? ghostPos)
    {
        var list = new List<(IModel, Position)>(paths.Count);
        foreach (var kvp in paths)
        {
            var m = kvp.Key;
            Position p;
            if (ReferenceEquals(m, ghostModel) && ghostPos.HasValue) p = ghostPos.Value;
            else if (kvp.Value.Count > 0) p = kvp.Value[^1];
            else p = m.Position;
            list.Add((m, p));
        }
        return list;
    }

    private readonly struct CohesionViolations
    {
        public readonly List<(IModel model, IModel nearest, Position pos, Position nearestPos, float dist)> TooFarFromAny;
        public readonly (IModel a, IModel b, Position pa, Position pb, float dist)? FarthestPair;

        public CohesionViolations(
            List<(IModel, IModel, Position, Position, float)> tooFar,
            (IModel, IModel, Position, Position, float)? farthest)
        { TooFarFromAny = tooFar; FarthestPair = farthest; }

        public bool Any => TooFarFromAny.Count > 0 || FarthestPair.HasValue;
    }

    private static CohesionViolations CheckCohesion(List<(IModel model, Position pos)> finals)
    {
        var tooFar = new List<(IModel, IModel, Position, Position, float)>();
        (IModel, IModel, Position, Position, float)? farPair = null;

        if (finals.Count <= 1) return new CohesionViolations(tooFar, null);

        for (int i = 0; i < finals.Count; i++)
        {
            float nearestDist = float.PositiveInfinity;
            int nearestIdx = -1;
            for (int j = 0; j < finals.Count; j++)
            {
                if (i == j) continue;
                // Shape- and facing-aware (#150) so the cohesion readout matches the server's measurement; a
                // model's current facing stands in for its projected end facing (this drives a display/repair
                // hint the server re-validates).
                float d = DistanceUtilities.GetBaseToBaseDistanceInches_3D(
                    finals[i].pos, finals[j].pos,
                    finals[i].model.BaseShape, finals[i].model.Facing,
                    finals[j].model.BaseShape, finals[j].model.Facing);
                if (d < nearestDist) { nearestDist = d; nearestIdx = j; }
                if (i < j && (!farPair.HasValue || d > farPair.Value.Item5))
                    farPair = (finals[i].model, finals[j].model, finals[i].pos, finals[j].pos, d);
            }
            if (nearestDist > GameWideConstants.MAX_MODEL_DISTANCE_FROM_ANY_OTHER_MODEL_INCHES && nearestIdx >= 0)
                tooFar.Add((finals[i].model, finals[nearestIdx].model, finals[i].pos, finals[nearestIdx].pos, nearestDist));
        }

        if (farPair.HasValue && farPair.Value.Item5 <= GameWideConstants.MAX_MODEL_DISTANCE_FROM_ALL_OTHER_MODELS_INCHES)
            farPair = null;

        return new CohesionViolations(tooFar, farPair);
    }

    private void DrawCohesionIndicators(ImDrawListPtr dl, List<(IModel model, Position pos)> finals, IModel? ghostModel)
    {
        var v = CheckCohesion(finals);

        // Rule A: line from ghost edge to its nearest neighbor edge, only if ghost itself is the violator
        if (ghostModel != null)
        {
            var ghostEntry = v.TooFarFromAny.FirstOrDefault(t => ReferenceEquals(t.model, ghostModel));
            if (ghostEntry.model != null)
                DrawDimensionLine(dl, ghostEntry.pos, ghostEntry.model.BaseRadiusInches,
                                      ghostEntry.nearestPos, ghostEntry.nearest.BaseRadiusInches);
        }

        // Rule B: bounding circle around the two farthest models
        if (v.FarthestPair.HasValue)
        {
            var f = v.FarthestPair.Value;
            DrawBoundingCircle(dl, f.pa, f.a.BaseRadiusInches, f.pb, f.b.BaseRadiusInches);
        }
    }

    private void DrawDimensionLine(ImDrawListPtr dl, Position a, float ra, Position b, float rb)
    {
        float dx = b.x - a.x;
        float dz = b.z - a.z;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        if (len < 0.0001f) return;
        float nx = dx / len, nz = dz / len;
        // Edge-of-base endpoints in inches
        float aEdgeX = a.x + nx * ra,  aEdgeZ = a.z + nz * ra;
        float bEdgeX = b.x - nx * rb,  bEdgeZ = b.z - nz * rb;

        var (ax, ay) = InchesToPixel(aEdgeX, aEdgeZ);
        var (bx, by) = InchesToPixel(bEdgeX, bEdgeZ);
        AddDottedLine(dl, new Vector2(ax, ay), new Vector2(bx, by), CohesionLineCol, 1f);

        // Perpendicular serif ticks at each endpoint
        // Pixel-space perpendicular (y axis is flipped vs z but symmetric so perpendicular formula holds)
        float lpx = bx - ax, lpy = by - ay;
        float lplen = MathF.Sqrt(lpx * lpx + lpy * lpy);
        if (lplen < 0.0001f) return;
        float px = -lpy / lplen, py = lpx / lplen;
        const float tick = 4f;
        dl.AddLine(new Vector2(ax - px * tick, ay - py * tick), new Vector2(ax + px * tick, ay + py * tick), CohesionLineCol, 1f);
        dl.AddLine(new Vector2(bx - px * tick, by - py * tick), new Vector2(bx + px * tick, by + py * tick), CohesionLineCol, 1f);
    }

    private void DrawTargeting(ImDrawListPtr dl, int screenW, int screenH,
        DefineMovementPathRequest request,
        PathTemplate pt,
        IReadOnlyDictionary<IModel, IReadOnlyList<Position>> paths,
        Position? ghostPos, float ghostExtraDist, bool group)
    {
        // Shooting aggregate is driven by committed paths so it doesn't flicker on rush-boundary hover.
        // Per-line shooting from the selected model + the charge overlay are ghost-aware.
        // #425 Cumbersome: "can't shoot when moving" - no post-move fire lines or shooter counts at all.
        bool canShootCommitted = request.NoShootAfterMoveRule == null;
        foreach (var m in paths.Keys)
            if (pt.GetTotalDistanceMoved(m) > request.MaxAdvanceDistance + 0.0001f) { canShootCommitted = false; break; }

        bool groupGhost = group && _groupGhostPositions != null;

        // Committed positions per own model (single-mode shooting aggregate uses these as-is).
        var committed = new Dictionary<IModel, Position>(paths.Count);
        foreach (var kvp in paths)
            committed[kvp.Key] = kvp.Value.Count > 0 ? kvp.Value[^1] : kvp.Key.Position;

        // Ghost-aware positions per own model. Single mode moves only the selected model to its live
        // ghost; group mode moves the whole unit to its pending phantom positions.
        var ghostAware = new Dictionary<IModel, Position>(committed);
        if (groupGhost)
        {
            foreach (var kvp in _groupGhostPositions!)
                if (ghostAware.ContainsKey(kvp.Key)) ghostAware[kvp.Key] = kvp.Value;
        }
        else if (_selectedModel != null && ghostPos.HasValue)
            ghostAware[_selectedModel] = ghostPos.Value;

        // Can the unit still shoot after this (ghost-aware) move? Every model must stay within Advance.
        bool canShootWithGhost = canShootCommitted;
        if (canShootWithGhost)
            foreach (var m in paths.Keys)
            {
                float total = pt.GetTotalDistanceMoved(m)
                    + Position.GetDistance2D(pt.GetModelLastPathPosition(m), ghostAware[m]);
                if (total > request.MaxAdvanceDistance + 0.0001f) { canShootWithGhost = false; break; }
            }

        // In group mode the aggregate counts track the live phantom; in single mode they stay on the
        // committed positions so they don't flicker as the one selected model crosses the rush boundary.
        var aggShootPos = groupGhost ? ghostAware : committed;
        bool aggCanShoot = groupGhost ? canShootWithGhost : canShootCommitted;

        var ourPlayerID = request.TargetPlayerID;
        uint enemyTextCol = ImGui.ColorConvertFloat4ToU32(new Vector4(0.60f, 1.00f, 0.60f, 1f));
        uint lineCol      = ImGui.ColorConvertFloat4ToU32(new Vector4(0.30f, 1.00f, 0.30f, 0.85f));
        uint midTextCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(0.60f, 1.00f, 0.60f, 1f));
        uint blockedLineCol = ImGui.ColorConvertFloat4ToU32(new Vector4(1.00f, 0.35f, 0.35f, 0.85f));
        uint coverLineCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(0.85f, 0.80f, 0.30f, 0.85f));
        uint coverTextCol   = ImGui.ColorConvertFloat4ToU32(new Vector4(0.95f, 0.85f, 0.35f, 1f));
        float lineH = ImGui.GetTextLineHeight();
        const float meleeRange = GameWideConstants.MELEE_RANGE_INCHES_HORIZONTAL;

        // Per-frame blocker snapshots: each enemy unit gets its own terrain+model-blocker list
        // because BuildModelBlockers excludes the defender unit (so it won't self-block).
        // Cost: one BuildModelBlockers call per enemy unit per frame. Cheap; the resulting
        // lists are walked many times during LoS checks below.
        IUnit ourUnit = request.UnitDataBinding.GetValue();
        var terrainSnapshot = _tableState.Terrain.Objects.ToList();
        var blockersByEnemyUnit = new Dictionary<IUnit, List<ITerrain>>(ReferenceEqualityComparer.Instance);
        // Skip enemy units not yet on the table: an Ambush unit sits in reserve at the origin (0,0,0) until
        // it arrives, so without this the overlay would draw fire lines to the table corner (GetIsOnBattlefield),
        // and the per-model checks below drop any stray unplaced model for good measure.
        foreach (IUnit enemyUnit in _tableState.Units.Objects)
        {
            if (!IsEnemyUnit(enemyUnit, request) || !enemyUnit.GetIsOnBattlefield()) continue;
            var modelBlockers = LineOfSightUtilities.BuildModelBlockers(_tableState, ourUnit, enemyUnit,
                _seeThroughFriendlyUnits);
            var combined = new List<ITerrain>(terrainSnapshot.Count + modelBlockers.Count);
            combined.AddRange(terrainSnapshot);
            combined.AddRange(modelBlockers);
            blockersByEnemyUnit[enemyUnit] = combined;
        }

        // LoS cache keyed by (attacker model, defender model) — values are committed-position
        // results only. The selected model's ghost-position LoS is computed fresh on use
        // because the ghost moves with the mouse and would invalidate cached values.
        var losCache = new Dictionary<(IModel, IModel), bool>();
        bool LoSCommitted(IModel attackerModel, Position attackerPos, IModel defenderModel, IUnit defenderUnit)
        {
            var key = (attackerModel, defenderModel);
            if (losCache.TryGetValue(key, out bool v)) return v;
            v = LineOfSightUtilities.HasLineOfSight(attackerPos, defenderModel.Position, blockersByEnemyUnit[defenderUnit]);
            losCache[key] = v;
            return v;
        }

        // #042 Indirect/Takedown/Blast: per-weapon sight overrides from the request, so the post-move
        // targeting overlay reflects weapons that ignore line of sight (a target behind terrain is still
        // shootable) or cover (no +1, no dashed "cover" line). Keyed by weapon name (unit-scoped today).
        // #425: the profiles describe the shot AFTER this move, so Indirect (Hold-only in 3.6) arrives here as an
        // ordinary weapon; a weapon that still ignores LoS (Quick Throw) keeps Sight-Blocker cover unless the
        // profile says otherwise.
        var sightByWeapon = new Dictionary<string, (bool ignoresLoS, bool ignoresCover, string? losRule, string? coverRule,
            bool ignoresBlockerCover)>();
        foreach (var profile in request.WeaponSightProfiles)
            sightByWeapon[profile.Weapon.Name] = (profile.IgnoresTerrain, profile.IgnoresCover,
                profile.LineOfSightIgnoreRule, profile.CoverIgnoreRule, profile.IgnoresSightBlockerCover);
        bool WeaponIgnoresLoS(IWeapon w) => sightByWeapon.TryGetValue(w.Name, out var s) && s.ignoresLoS;
        bool WeaponIgnoresCover(IWeapon w) => sightByWeapon.TryGetValue(w.Name, out var s) && s.ignoresCover;
        bool WeaponIgnoresBlockerCover(IWeapon w) => sightByWeapon.TryGetValue(w.Name, out var s) && s.ignoresBlockerCover;
        // #052: the alias-aware attribution suffix for a weapon, e.g. " (Indirect ignores line of sight)".
        string WeaponSightSuffix(IWeapon w) => sightByWeapon.TryGetValue(w.Name, out var s)
            ? SightRuleLabel.Parenthetical(s.coverRule, s.losRule) : string.Empty;

        // #102: per-(weapon, enemy-unit) effective shooting range from the request, for when a range-modifier
        // rule changes it (Increased Shooting Range widens the mover's reach; Ranged Shrouding narrows it for
        // that enemy). Falls back to the weapon's base range — keeps this post-move preview in step with the
        // authoritative ChooseRangedAttackStage range check.
        var rangeOverrideByWeaponAndEnemy = new Dictionary<(string, UnitID), float>();
        foreach (var ov in request.WeaponRangeOverrides)
            rangeOverrideByWeaponAndEnemy[(ov.WeaponName, ov.EnemyUnitId)] = ov.EffectiveRangeInches;
        float EffectiveWeaponRange(IWeapon w, IUnit enemyUnit) =>
            rangeOverrideByWeaponAndEnemy.TryGetValue((w.Name, enemyUnit.ID), out float r) ? r : w.RangeInches;

        // 1) Per-enemy-unit aggregate text: shooting weapon counts (green) + charger count (yellow), combined.
        foreach (IUnit enemyUnit in _tableState.Units.Objects)
        {
            if (!IsEnemyUnit(enemyUnit, request) || !enemyUnit.GetIsOnBattlefield()) continue;
            var aliveEnemies = enemyUnit.Models
                .Where(em => em.GetIsAlive() && (em.Position.x != 0f || em.Position.z != 0f)).ToList();
            if (aliveEnemies.Count == 0) continue;

            // Shooting weapon counts (group: live phantom; single: committed), only when our unit can shoot.
            var weaponCounts = new Dictionary<string, int>();
            if (aggCanShoot)
            {
                foreach (var kvp in aggShootPos)
                {
                    IModel ourModel = kvp.Key;
                    Position from = kvp.Value;
                    foreach (var w in ourModel.Weapons)
                    {
                        if (!w.IsRanged()) continue;
                        bool ignoresLoS = WeaponIgnoresLoS(w);
                        bool inRange = false;
                        foreach (var em in aliveEnemies)
                        {
                            float b2b = DistanceUtilities.GetBaseToBaseDistanceInches_2D(
                                from, em.Position, ourModel.BaseShape, ourModel.Facing, em.BaseShape, em.Facing);
                            if (b2b > EffectiveWeaponRange(w, enemyUnit)) continue;
                            // Indirect/Takedown ignore line of sight, so only range gates them.
                            if (!ignoresLoS && !LoSCommitted(ourModel, from, em, enemyUnit)) continue;
                            inRange = true; break;
                        }
                        if (inRange)
                        {
                            weaponCounts.TryGetValue(w.Name, out int c);
                            weaponCounts[w.Name] = c + 1;
                        }
                    }
                }
            }

            // Charger count (ghost-aware — selected model uses live ghost position).
            int chargers = 0;
            foreach (var kvp in ghostAware)
            {
                IModel ourModel = kvp.Key;
                Position from = kvp.Value;
                foreach (var em in aliveEnemies)
                {
                    float b2b = DistanceUtilities.GetBaseToBaseDistanceInches_2D(
                        from, em.Position, ourModel.BaseShape, ourModel.Facing, em.BaseShape, em.Facing);
                    if (b2b <= meleeRange) { chargers++; break; }
                }
            }

            if (weaponCounts.Count == 0 && chargers == 0) continue;

            // Build combined display lines (charge line first, then shooting weapons).
            var lines = new List<(string text, uint color)>();
            if (chargers > 0)
                lines.Add((ChargeCountLabel(request, enemyUnit, chargers), ChargeTextCol));
            foreach (var kv in weaponCounts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key))
                lines.Add(($"{kv.Value}x {kv.Key}", enemyTextCol));

            float blockH = lines.Count * lineH;
            float blockW = 0f;
            var sizes = new Vector2[lines.Count];
            for (int i = 0; i < lines.Count; i++) { sizes[i] = ImGui.CalcTextSize(lines[i].text); if (sizes[i].X > blockW) blockW = sizes[i].X; }

            float ecz = aliveEnemies.Average(em => em.Position.z);
            var (_, cpy) = InchesToPixel(0, ecz);

            // Unit's horizontal screen-pixel extent (base edges included).
            float minPx = float.MaxValue, maxPx = float.MinValue;
            foreach (var em in aliveEnemies)
            {
                var (epx, _) = InchesToPixel(em.Position.x, em.Position.z);
                float r = em.BaseRadiusInches * _scale;
                if (epx - r < minPx) minPx = epx - r;
                if (epx + r > maxPx) maxPx = epx + r;
            }

            const float margin = 12f;
            float xLeftAnchor  = maxPx + margin;
            float xRightAnchor = minPx - margin - blockW;
            float xAnchor = xLeftAnchor + blockW <= screenW - 4f ? xLeftAnchor : xRightAnchor;
            float yTop = cpy - blockH * 0.5f;
            for (int i = 0; i < lines.Count; i++)
                dl.AddText(new Vector2(xAnchor, yTop + i * lineH), lines[i].color, lines[i].text);
        }

        // Charge line: short edge-to-edge line from the selected model's ghost to its nearest chargeable enemy model.
        if (_selectedModel != null && ghostPos.HasValue)
        {
            IModel? nearestChargeTarget = null;
            float nearestB2B = float.MaxValue;
            foreach (IUnit enemyUnit in _tableState.Units.Objects)
            {
                if (!IsEnemyUnit(enemyUnit, request) || !enemyUnit.GetIsOnBattlefield()) continue;
                foreach (var em in enemyUnit.Models)
                {
                    if (!em.GetIsAlive()) continue;
                    float b2b = DistanceUtilities.GetBaseToBaseDistanceInches_2D(
                        ghostPos.Value, em.Position, _selectedModel.BaseShape, _selectedModel.Facing, em.BaseShape, em.Facing);
                    if (b2b > meleeRange) continue;
                    if (b2b < nearestB2B) { nearestB2B = b2b; nearestChargeTarget = em; }
                }
            }
            if (nearestChargeTarget != null)
            {
                float ax = ghostPos.Value.x, az = ghostPos.Value.z;
                float bx = nearestChargeTarget.Position.x, bz = nearestChargeTarget.Position.z;
                float dx = bx - ax, dz = bz - az;
                float centerDist = MathF.Sqrt(dx * dx + dz * dz);
                if (centerDist > 0.0001f)
                {
                    float nx = dx / centerDist, nz = dz / centerDist;
                    float aEdgeX = ax + nx * _selectedModel.BaseRadiusInches;
                    float aEdgeZ = az + nz * _selectedModel.BaseRadiusInches;
                    float bEdgeX = bx - nx * nearestChargeTarget.BaseRadiusInches;
                    float bEdgeZ = bz - nz * nearestChargeTarget.BaseRadiusInches;
                    var (px0, py0) = InchesToPixel(aEdgeX, aEdgeZ);
                    var (px1, py1) = InchesToPixel(bEdgeX, bEdgeZ);
                    dl.AddLine(new Vector2(px0, py0), new Vector2(px1, py1), ChargeLineCol, 2f);
                }
            }
        }

        // 2) Fire lines from the shooting model(s). Single mode draws just the selected model
        // (ghost-aware, with weapon-name labels and blocked-shot stubs). Group mode draws a clear-shot
        // line from EVERY model in the unit (committed positions) but suppresses per-line labels and
        // blocked stubs — the per-enemy aggregate above already lists "Nx Weapon", so labels here would
        // just be noise.
        if (!canShootWithGhost) return;

        var attackers = new List<(IModel model, Position pos)>();
        if (group)
        {
            // Whole unit, live phantom positions — fire lines track the mouse before committing.
            foreach (var kvp in ghostAware) attackers.Add((kvp.Key, kvp.Value));
        }
        else
        {
            if (_selectedModel == null) return;
            attackers.Add((_selectedModel, ghostPos ?? committed[_selectedModel]));
        }
        bool drawLabels = !group;
        const float stagger = 6f;

        foreach (var (attacker, selPos) in attackers)
        {
            var selRanged = attacker.Weapons.Where(w => w.IsRanged()).ToList();
            if (selRanged.Count == 0) continue;

            // For each weapon, prefer the nearest in-range enemy model with line of sight (clear shot).
            // If no in-range model has LoS, fall back to the nearest in-range model overall as a
            // "blocked" target — rendered (single mode only) with a red stub + X at the block point.
            var byTarget = new Dictionary<IModel, List<IWeapon>>();
            var coverTargets = new HashSet<IModel>(ReferenceEqualityComparer.Instance);
            var blockedByTarget = new Dictionary<IModel, (List<IWeapon> weapons, IUnit enemyUnit)>();
            foreach (IUnit enemyUnit in _tableState.Units.Objects)
            {
                if (!IsEnemyUnit(enemyUnit, request) || !enemyUnit.GetIsOnBattlefield()) continue;
                var aliveEnemies = enemyUnit.Models
                .Where(em => em.GetIsAlive() && (em.Position.x != 0f || em.Position.z != 0f)).ToList();
                if (aliveEnemies.Count == 0) continue;

                var unitBlockers = blockersByEnemyUnit[enemyUnit];
                foreach (var w in selRanged)
                {
                    bool ignoresLoS = WeaponIgnoresLoS(w);
                    bool ignoresCover = WeaponIgnoresCover(w);
                    IModel? nearestClear   = null; float nearestClearB2B   = float.MaxValue;
                    IModel? nearestInRange = null; float nearestInRangeB2B = float.MaxValue;
                    ESightLineEffect nearestClearEffect = ESightLineEffect.Clear;
                    foreach (var em in aliveEnemies)
                    {
                        float b2b = DistanceUtilities.GetBaseToBaseDistanceInches_2D(
                            selPos, em.Position, attacker.BaseShape, attacker.Facing, em.BaseShape, em.Facing);
                        if (b2b > EffectiveWeaponRange(w, enemyUnit)) continue;
                        if (b2b < nearestInRangeB2B) { nearestInRangeB2B = b2b; nearestInRange = em; }
                        // #201: evaluate with the proximity exceptions so a hypothetical position
                        // hugging a wall previews the same no-cover verdict the cover stage rolls.
                        var effect = LineOfSightUtilities.EvaluateSightLine(selPos, em.Position, unitBlockers,
                            new CoverContext(selPos, attacker.BaseShape, attacker.Facing,
                                em.Position, em.BaseShape, em.Facing),
                            _coverProximityExceptions);
                        // #042 a weapon that ignores LoS still hits along a blocked line; Blast and friends ignore
                        // cover (no dashed cover line). #425: the blocked line is "behind Sight Blockers" - cover,
                        // unless the weapon also ignores the cover a Sight Blocker grants (Indirect on a Hold, which
                        // a post-move preview never is). Approximation kept from before: a line that crosses both a
                        // blocker and Cover terrain reads as the blocker (CoverMajority reads every piece).
                        if (ignoresLoS && effect == ESightLineEffect.Blocking)
                            effect = WeaponIgnoresBlockerCover(w) ? ESightLineEffect.Clear : ESightLineEffect.Cover;
                        if (ignoresCover && effect == ESightLineEffect.Cover) effect = ESightLineEffect.Clear;
                        if (effect != ESightLineEffect.Blocking)
                        {
                            if (b2b < nearestClearB2B) { nearestClearB2B = b2b; nearestClear = em; nearestClearEffect = effect; }
                        }
                    }
                    if (nearestClear != null)
                    {
                        if (!byTarget.TryGetValue(nearestClear, out var list)) byTarget[nearestClear] = list = new List<IWeapon>();
                        list.Add(w);
                        if (nearestClearEffect == ESightLineEffect.Cover) coverTargets.Add(nearestClear);
                    }
                    else if (nearestInRange != null)
                    {
                        if (!blockedByTarget.TryGetValue(nearestInRange, out var entry))
                            blockedByTarget[nearestInRange] = entry = (new List<IWeapon>(), enemyUnit);
                        entry.weapons.Add(w);
                    }
                }
            }

            foreach (var kvp in byTarget)
            {
                var target = kvp.Key;
                var weapons = kvp.Value.OrderBy(w => w.Name).ToList();
                int n = weapons.Count;
                bool inCover = coverTargets.Contains(target);
                uint thisLineCol = inCover ? coverLineCol : lineCol;
                uint thisTextCol = inCover ? coverTextCol : midTextCol;

                var (ax, ay) = InchesToPixel(selPos.x, selPos.z);
                var (bx, by) = InchesToPixel(target.Position.x, target.Position.z);
                float dx = bx - ax, dy = by - ay;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 0.001f) continue;
                float perpX = -dy / len, perpY = dx / len;

                for (int i = 0; i < n; i++)
                {
                    float offset = (i - (n - 1) * 0.5f) * stagger;
                    var sa = new Vector2(ax + perpX * offset, ay + perpY * offset);
                    var sb = new Vector2(bx + perpX * offset, by + perpY * offset);
                    if (inCover) AddDottedLine(dl, sa, sb, thisLineCol, 1.5f);
                    else         dl.AddLine(sa, sb, thisLineCol, 1.5f);
                }

                if (!drawLabels) continue;

                // Weapon name labels stacked beside the line midpoint (screen-right by default,
                // flipped to screen-left if right side would clip the window edge). When the shot
                // passes through cover terrain, append "(cover)" so the +1 defense modifier shows inline.
                float mx = (ax + bx) * 0.5f, my = (ay + by) * 0.5f;
                float blockH = n * lineH;
                float blockW = 0f;
                string[] labels = new string[n];
                var sizes = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    string coverTag = inCover ? " (cover)" : string.Empty;
                    labels[i] = $"{weapons[i].Name}{coverTag}{WeaponSightSuffix(weapons[i])}";
                    sizes[i] = ImGui.CalcTextSize(labels[i]);
                    if (sizes[i].X > blockW) blockW = sizes[i].X;
                }
                const float margin = 8f;
                float xLeftAnchor  = mx + margin;
                float xRightAnchor = mx - margin - blockW;
                float xAnchor = xLeftAnchor + blockW <= screenW - 4f ? xLeftAnchor : xRightAnchor;
                xAnchor = Math.Clamp(xAnchor, 4f, MathF.Max(4f, screenW - blockW - 4f));
                float yTop = my - blockH * 0.5f;
                yTop = Math.Clamp(yTop, 4f, MathF.Max(4f, screenH - blockH - 4f));
                for (int i = 0; i < n; i++)
                    dl.AddText(new Vector2(xAnchor, yTop + i * lineH), thisTextCol, labels[i]);
            }

            // Blocked-shot stubs are single-mode only (too noisy when every model draws them).
            if (!drawLabels) continue;
            foreach (var kvp in blockedByTarget)
            {
                var target = kvp.Key;
                var weapons = kvp.Value.weapons.OrderBy(w => w.Name).ToList();
                int n = weapons.Count;

                var hit = LineOfSightUtilities.GetFirstBlockingHit(selPos, target.Position,
                    blockersByEnemyUnit[kvp.Value.enemyUnit]);
                if (!hit.HasValue) continue; // sanity: we only land here when LoS failed, so a blocker exists

                var (ax, ay) = InchesToPixel(selPos.x, selPos.z);
                var (bx, by) = InchesToPixel(hit.Value.hit.x, hit.Value.hit.z);
                float dx = bx - ax, dy = by - ay;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 0.001f) continue;
                float perpX = -dy / len, perpY = dx / len;

                for (int i = 0; i < n; i++)
                {
                    float offset = (i - (n - 1) * 0.5f) * stagger;
                    var sa = new Vector2(ax + perpX * offset, ay + perpY * offset);
                    var sb = new Vector2(bx + perpX * offset, by + perpY * offset);
                    dl.AddLine(sa, sb, blockedLineCol, 1.5f);
                }

                // X marker at the block point
                const float xSize = 6f;
                dl.AddLine(new Vector2(bx - xSize, by - xSize), new Vector2(bx + xSize, by + xSize), blockedLineCol, 2f);
                dl.AddLine(new Vector2(bx - xSize, by + xSize), new Vector2(bx + xSize, by - xSize), blockedLineCol, 2f);

                // Weapon name labels stacked at the midpoint of the stub.
                float mx = (ax + bx) * 0.5f, my = (ay + by) * 0.5f;
                float blockH = n * lineH;
                float blockW = 0f;
                var sizes = new Vector2[n];
                for (int i = 0; i < n; i++) { sizes[i] = ImGui.CalcTextSize(weapons[i].Name); if (sizes[i].X > blockW) blockW = sizes[i].X; }
                const float margin = 8f;
                float xLeftAnchor  = mx + margin;
                float xRightAnchor = mx - margin - blockW;
                float xAnchor = xLeftAnchor + blockW <= screenW - 4f ? xLeftAnchor : xRightAnchor;
                float yTop = my - blockH * 0.5f;
                for (int i = 0; i < n; i++)
                    dl.AddText(new Vector2(xAnchor, yTop + i * lineH), blockedLineCol, weapons[i].Name);
            }
        }
    }

    private void DrawBoundingCircle(ImDrawListPtr dl, Position a, float ra, Position b, float rb)
    {
        float dx = b.x - a.x;
        float dz = b.z - a.z;
        float centerDist = MathF.Sqrt(dx * dx + dz * dz);
        if (centerDist < 0.0001f) return;
        float nx = dx / centerDist, nz = dz / centerDist;
        // Far edges of each base, along the line between centers
        float aFarX = a.x - nx * ra,  aFarZ = a.z - nz * ra;
        float bFarX = b.x + nx * rb,  bFarZ = b.z + nz * rb;
        float midX = (aFarX + bFarX) * 0.5f;
        float midZ = (aFarZ + bFarZ) * 0.5f;
        float radiusInches = (centerDist + ra + rb) * 0.5f;

        var (cx, cy) = InchesToPixel(midX, midZ);
        AddDottedCircle(dl, new Vector2(cx, cy), radiusInches * _scale, CohesionLineCol, 1f);
    }

    /// <summary>
    /// #317: "you asked to go there, and here is what stopped you" - the model's pose as it WOULD have been
    /// without the difficult-terrain clamp, in pale gray, joined to the real (clamped) ghost by a dotted gray
    /// line. The link continues the same dotted gray a difficult-crossing path already draws, so the whole
    /// route reads as one line that changes character where the terrain bites.
    /// </summary>
    private void DrawDifficultShortfall(ImDrawListPtr dl, IModel model, Position clamped, Position wouldBe,
        Float2 facing)
    {
        var (cx, cy) = InchesToPixel(clamped.x, clamped.z);
        var (wx, wy) = InchesToPixel(wouldBe.x, wouldBe.z);
        AddDottedLine(dl, new Vector2(cx, cy), new Vector2(wx, wy), DifficultPathCol, 2f);
        ModelBaseRenderer.DrawFilledImGui(dl, model.BaseShape, new Vector2(wx, wy), _scale, ShortfallFill,
            ShortfallOutline, 1.5f, facing);
        ModelBaseRenderer.DrawHeadingImGui(dl, model.BaseShape, new Vector2(wx, wy), _scale, facing, ShortfallOutline);
    }

    /// <summary>
    /// #317: the two-line reason a terrain rule shaped this move - the rule name, then what it cost - centred
    /// above the pose it is explaining (the shortfall phantom at the far end of a difficult move, or the swept
    /// footprint at first contact with an impassible piece). Shared so both rules speak in the same voice and
    /// in the same spot relative to the model they're about.
    /// </summary>
    private void DrawTerrainReasonLabel(ImDrawListPtr dl, Position at, float radiusInches,
        string header, string detail, uint color)
    {
        var (px, py) = InchesToPixel(at.x, at.z);
        float lineH  = ImGui.GetTextLineHeight();
        float top    = py - radiusInches * _scale - lineH * 2f - 4f;
        Vector2 headerSize = ImGui.CalcTextSize(header);
        Vector2 detailSize = ImGui.CalcTextSize(detail);
        dl.AddText(new Vector2(px - headerSize.X * 0.5f, top), color, header);
        dl.AddText(new Vector2(px - detailSize.X * 0.5f, top + lineH), color, detail);
    }

    private static void AddDottedLine(ImDrawListPtr dl, Vector2 a, Vector2 b, uint color, float thickness,
        float dashLen = 5f, float gapLen = 4f)
    {
        Vector2 d = b - a;
        float len = MathF.Sqrt(d.X * d.X + d.Y * d.Y);
        if (len < 0.01f) return;
        Vector2 dir = d / len;
        float t = 0f;
        while (t < len)
        {
            float t2 = MathF.Min(t + dashLen, len);
            dl.AddLine(a + dir * t, a + dir * t2, color, thickness);
            t = t2 + gapLen;
        }
    }

    private static void AddDottedCircle(ImDrawListPtr dl, Vector2 center, float radius, uint color, float thickness)
    {
        if (radius < 1f) return;
        // Aim for ~6px dashes around the circumference.
        float circ = MathF.PI * 2f * radius;
        int dashes = Math.Clamp((int)MathF.Round(circ / 10f), 12, 200);
        float step = MathF.PI * 2f / (dashes * 2);
        for (int i = 0; i < dashes; i++)
        {
            float a0 = step * (i * 2);
            float a1 = step * (i * 2 + 1);
            Vector2 p0 = new(center.X + MathF.Cos(a0) * radius, center.Y + MathF.Sin(a0) * radius);
            Vector2 p1 = new(center.X + MathF.Cos(a1) * radius, center.Y + MathF.Sin(a1) * radius);
            dl.AddLine(p0, p1, color, thickness);
        }
    }

    private List<ModelMoveEntry> AutoAdvance(DefineMovementPathRequest request)
    {
        var models = request.UnitDataBinding.GetValue().ModelBindings;

        var enemyPositions = new List<Position>();
        foreach (var u in _tableState.Units.Objects)
        {
            if (!IsEnemyUnit(u, request)) continue;
            foreach (var m in u.Models)
                if (m.GetIsAlive()) enemyPositions.Add(m.Position);
        }

        if (enemyPositions.Count == 0) return StayInPlace(request);

        float cx = models.Average(mb => mb.GetValue().Position.x);
        float cz = models.Average(mb => mb.GetValue().Position.z);

        var nearest = enemyPositions
            .OrderBy(p => (p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz))
            .First();

        float dx   = nearest.x - cx;
        float dz   = nearest.z - cz;
        float dist = MathF.Sqrt(dx * dx + dz * dz);
        if (dist < 0.01f) return StayInPlace(request);

        float step = Math.Min(request.MaxAdvanceDistance - 0.001f, Math.Max(0f, dist - 1f));

        // #155: shrink the shared step so no model's straight path violates the difficult-terrain cap
        // (the whole unit moves by one delta, so the most-constrained model governs). Without this an
        // auto-advance across difficult terrain could submit a move the authoritative stage rejects.
        if (!request.IgnoresDifficultTerrain && step > 0.001f)
        {
            var terrain = _tableState.Terrain.Objects.ToList();
            float ux = dx / dist, uz = dz / dist;
            foreach (var mb in models)
            {
                if (mb.GetValue() is not IModel m || !m.GetIsAlive()) continue;
                var from = new Float2(m.Position.x, m.Position.z);
                var to   = new Float2(m.Position.x + ux * step, m.Position.z + uz * step);
                step = MathF.Min(step, MovementUtilities.ClampTravelForDifficultTerrain(
                    from, to, traveledBeforeSegmentInches: 0f, pathAlreadyCrossedDifficultTerrain: false,
                    m.BaseShape, m.Facing, terrain, request.IgnoresDifficultTerrain));
            }
            if (step <= 0.001f) return StayInPlace(request);
        }

        float ndx  = dx / dist * step;
        float ndz  = dz / dist * step;

        return models.Select(mb =>
        {
            var m = mb.GetValue();
            return new ModelMoveEntry(mb, new List<Position> { new Position(m.Position.x + ndx, m.Position.z + ndz) });
        }).ToList();
    }

    private static List<ModelMoveEntry> StayInPlace(DefineMovementPathRequest request) =>
        request.UnitDataBinding.GetValue().ModelBindings
            .Select(mb => new ModelMoveEntry(mb, new List<Position>()))
            .ToList();

    private void Complete(TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>> tcs, List<ModelMoveEntry> entries) =>
        CompleteWith(tcs, new Selected<List<ModelMoveEntry>>(entries));

    /// <summary> Abandon the move. Nothing has moved yet, so the stage returns to the action menu. </summary>
    private void CompleteCancelled(TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>> tcs) =>
        CompleteWith(tcs, new Cancelled<List<ModelMoveEntry>>());

    private void CompleteWith(TaskCompletionSource<CancellableResult<List<ModelMoveEntry>>> tcs,
        CancellableResult<List<ModelMoveEntry>> result)
    {
        lock (_lock)
        {
            _request       = null;
            _tcs           = null;
            _pathTemplate  = null;
            _selectedModel = null;
        }
        tcs.SetResult(result);
    }

    private (float x, float z) PixelToInches(float px, float py) =>
        ((px - _originX) / _scale, _tableH - (py - _originY) / _scale);

    private (float px, float py) InchesToPixel(float x, float z) =>
        (_originX + x * _scale, _originY + (_tableH - z) * _scale);

    // #326: one implementation, in ModelRoster, so the roster's "/ 12"" and this panel's own readouts can
    // never render the same number two ways.
    private static string FormatInches(float value) => ModelRoster.FormatInches(value);

    private bool IsOverTable(float px, float py) =>
        px >= _originX && py >= _originY &&
        px <= _originX + GameWideConstants.DEFAULT_TABLE_WIDTH_INCHES * _scale &&
        py <= _originY + _tableH * _scale;
}
