using FDG;

namespace FdgRaylib.Rendering.Resolvers;

/// <summary>
/// #472 — implemented by a GUI resolver that has given some models a new spot which the engine has not
/// written yet, so their real base is about to be vacated.
///
/// <para>A reposition placement (Teleport, Fanatic, reposition-at-activation) defers every write until
/// the whole placement is accepted (#269), so until Done each model is on the table twice: its real base
/// at the old spot and the resolver's cyan base at the new one. Drawn solid, an old base sitting under a
/// neighbour's new spot read as one model stacked on another (Chris's R4 Shifters, 2026-11-04). The
/// renderer asks this seam which models are leaving and draws their real base as a faint outline instead,
/// so each old/new pair reads as a move.</para>
///
/// <para>Read on the main thread from the Raylib canvas pass, like <see cref="IGhostFieldSource"/>.</para>
/// </summary>
public interface IVacatingModelSource
{
    /// <summary>
    /// True when <paramref name="model"/> already has a new spot in the pending placement, so its real
    /// base is the spot it is leaving. False for a model this resolver is not placing, or has not placed yet.
    /// </summary>
    bool IsVacating(IModel model);
}
