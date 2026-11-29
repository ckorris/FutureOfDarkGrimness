using System.Numerics;
using ImGuiNET;

namespace FdgRaylib.Rendering;

/// <summary>
/// The Advance / Rush hues, shared by every resolver that tints a model by which action a distance commits it
/// to: the movement resolver's path bands (#468) and the two-band reposition placement (#471 Teleport), so a
/// green ghost means "Advance" and a yellow one "Rush" wherever the player meets them.
/// </summary>
internal static class MoveBandColors
{
    internal static readonly Vector4 Advance = new(0.25f, 0.95f, 0.25f, 1f);
    internal static readonly Vector4 Rush    = new(1.00f, 0.92f, 0.20f, 1f);

    internal static uint AdvanceAt(float alpha) => ImGui.ColorConvertFloat4ToU32(Advance with { W = alpha });
    internal static uint RushAt(float alpha)    => ImGui.ColorConvertFloat4ToU32(Rush with { W = alpha });
}
