namespace FdgLab.Export;

/// <summary>
/// One C1 row (docs/tactician-c1-schema.md sec 1): the PositionEncoder vector plus the decision
/// taken at that boundary. Labels (Result/ObjDiffNorm/RoundsPlayed) start unset and are filled in
/// by <see cref="SelfPlayDriver"/> once the game's outcome is known (schema: "labels are joined
/// at game end").
/// </summary>
public sealed class ExportRow
{
    public string GameId = "";
    public int Boundary;
    public int Round;
    public int ActingSlot;
    public float[] Features = Array.Empty<float>();
    public int ChosenUnit = -1;
    public string ChosenAction = "";
    public string ChosenMacro = "";

    // v3 (#191 step 11 S1): what the shipping hand evaluator said about this state, for the ACTING
    // side, at this boundary. Not a feature - the offline baseline step 13 must beat before any
    // bench time is spent on a net ("is the net a better predictor of the outcome than the
    // evaluator it would replace, on the same rows").
    public float HandValue;

    public float Result;
    public float ObjDiffNorm;
    public int RoundsPlayed;

    // Schema v4 (#191 Phase D): what the search weighed at this boundary, when a search ran here.
    // Null for a non-searching profile and for an activation where the search fell back to A.
    public ExportDecision? Decision;
}

/// <summary>
/// Schema v4's per-decision record (docs/tactician-c1-schema.md sec 9): the board as tokens BEFORE
/// the decision, and the search's root - every unit branch and every candidate with its prior, its
/// visits and its value - AFTER it. Written for every searched activation, never subsampled.
/// </summary>
public sealed class ExportDecision
{
    public List<float[]> Units = new();
    public List<float[]> Objectives = new();
    public List<ExportBranch> Branches = new();
    public int ChosenBranch = -1;
    public int ChosenEdge = -1;
    public float RootValue;
    public int Iterations;
    // True when the played edge was SAMPLED from the visits (self-play exploration, plan 11.3):
    // ChosenBranch / ChosenEdge are then what was played, not the search's most-visited edge.
    public bool Explored;
}

public sealed class ExportBranch
{
    public int Token = -1;      // row of this unit in Units
    public float Prior;         // the hand policy's level-1 prior
    public int Visits;
    public List<ExportEdge> Edges = new(); // empty when the search never enumerated this unit
}

public sealed class ExportEdge
{
    public float[] F = Array.Empty<float>(); // TokenEncoder.CandidateWidth
    public int TE = -1;         // target enemy row in Units
    public int TO = -1;         // target objective row in Objectives
    public int TA = -1;         // target ally row in Units
    public float Prior;         // the hand policy's level-2 prior
    public int Visits;
    public float Value;         // mean backed-up value for the acting side, 0 when unvisited
    public bool Closed;
}
