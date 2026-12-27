namespace FdgRaylib;

/// <summary>
/// Where the .fdgarmy file dialogs open by default. Every army Save/Load in the app (lobby, Army Builder,
/// Army Forge, share-link import) starts in the "armies" folder rather than dumping the user in the
/// application root, which is full of DLLs and nothing they'd ever pick.
///
/// <para>#402: the folder has subfolders (the shipped layout splits it into <c>GDF/</c> and <c>AoF/</c>),
/// so this is where the Load/Save dialogs OPEN, not where the armies necessarily are. The lobby's
/// <see cref="ArmyCatalog"/> scan recurses; nothing reads the folder names.</para>
///
/// <para>Two candidates, in order: beside the executable (the shipped layout - <c>scripts/build-dist.sh</c>
/// copies the repo's <c>armies/</c> next to the binary) and under the working directory (a
/// <c>dotnet run</c> from the repo root, where the output folder is several levels down from
/// <c>armies/</c>). Then a dev-only third: the executable's ancestors, a few levels up. An IDE launch
/// (Visual Studio, Rider) sets the working directory to the OUTPUT folder, so both candidates above are
/// <c>bin/Debug/net8.0/</c>, which has no <c>armies/</c> - the lobby's Random button and starter armies
/// silently found nothing. A shipped build never gets that far: its folder is beside the executable.
/// Nothing existing falls back to "", i.e. the previous behavior.</para>
/// </summary>
public static class ArmyPaths
{
    /// <summary>Folder name looked for beside the executable and under the working directory.</summary>
    public const string DirectoryName = "armies";

    /// <summary>
    /// A default path for the TinyDialogs open/save dialogs, or "" when no armies folder was found.
    /// tinyfiledialogs reads a trailing separator as "open this directory with no preset file name", so
    /// the Save dialogs still get an empty name box the user types into.
    /// </summary>
    public static string DefaultDialogPath =>
        FolderPath is { } dir ? dir + Path.DirectorySeparatorChar : "";

    /// <summary>The armies folder, or null if neither candidate location exists.</summary>
    public static string? FolderPath =>
        FindIn(AppContext.BaseDirectory, Directory.GetCurrentDirectory())
        ?? FindAbove(AppContext.BaseDirectory, MaxLevelsUp);

    /// <summary>How far above the executable <see cref="FindAbove"/> looks. The repo root is four levels
    /// up from <c>FdgRaylib/bin/Debug/net8.0/</c>, five with a runtime-identifier folder; one spare.
    /// Bounded so a stray "armies" folder high up the disk is never mistaken for ours.</summary>
    internal const int MaxLevelsUp = 6;

    /// <summary>Nearest ancestor of <paramref name="start"/> (not <paramref name="start"/> itself) with an
    /// armies subfolder, looking at most <paramref name="maxLevels"/> levels up, or null.</summary>
    internal static string? FindAbove(string start, int maxLevels)
    {
        DirectoryInfo? dir = new DirectoryInfo(start).Parent;
        for (int i = 0; i < maxLevels && dir is not null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, DirectoryName);
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>First <paramref name="roots"/> entry with an armies subfolder, or null. Takes the roots as
    /// an argument so the search order is testable without moving the process working directory.</summary>
    internal static string? FindIn(params string[] roots)
    {
        foreach (string root in roots)
        {
            string candidate = Path.Combine(root, DirectoryName);
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }
}
