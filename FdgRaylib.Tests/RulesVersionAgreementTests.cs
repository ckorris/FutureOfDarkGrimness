using System.Text.RegularExpressions;
using FDG;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #483: the OPR ruleset a release names lives in three places that nothing else ties together - the engine's
// OprRulesVersion.CurrentStamp ("OPR v3.6.1", the stamp inside every save and book) and RULES_VERSION ("OPR_3_6_1") in
// scripts/build-dist.sh and .github/workflows/release.yml (archive names, release title, binary ProductVersion). A rules
// bump that misses one ships a release whose file names disagree with the stamp its saves carry.
[TestFixture]
public class RulesVersionAgreementTests
{
    // CurrentStamp "OPR v3.6.1" -> "OPR_3_6_1".
    private static string StampAsRulesVersion() =>
        Regex.Replace(OprRulesVersion.CurrentStamp.Trim(), @"^OPR v", "OPR_").Replace('.', '_');

    private static string? RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))
                && Directory.Exists(Path.Combine(dir.FullName, "scripts"))) return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }

    private static string Read(string relative)
    {
        string? root = RepoRoot();
        if (root is null) { Assert.Ignore("Source tree not reachable from the test output."); return ""; }
        string path = Path.Combine(root, relative);
        Assert.That(File.Exists(path), Is.True, $"{relative} has moved - update this test");
        return File.ReadAllText(path);
    }

    [Test]
    public void TheStampConvention_MapsToTheRulesVersionForm()
    {
        Assert.That(StampAsRulesVersion(), Does.Match(@"^OPR_\d+_\d+_\d+$"),
            "CurrentStamp must be 'OPR vX.Y.Z' so it maps to the OPR_X_Y_Z form the scripts use");
    }

    [Test]
    public void BuildDistScript_RulesVersion_MatchesTheEngineStamp()
    {
        Match m = Regex.Match(Read("scripts/build-dist.sh"), @"^RULES_VERSION=""\$\{RULES_VERSION:-(?<v>[^}]+)\}""", RegexOptions.Multiline);
        Assert.That(m.Success, Is.True, "RULES_VERSION default not found in scripts/build-dist.sh");
        Assert.That(m.Groups["v"].Value, Is.EqualTo(StampAsRulesVersion()),
            "scripts/build-dist.sh RULES_VERSION must name the ruleset OprRulesVersion.CurrentStamp says (CLAUDE.md, Versioning)");
    }

    [Test]
    public void ReleaseWorkflow_RulesVersion_MatchesTheEngineStamp()
    {
        Match m = Regex.Match(Read(".github/workflows/release.yml"), @"^\s*RULES_VERSION:\s*(?<v>\S+)\s*$", RegexOptions.Multiline);
        Assert.That(m.Success, Is.True, "RULES_VERSION not found in .github/workflows/release.yml");
        Assert.That(m.Groups["v"].Value, Is.EqualTo(StampAsRulesVersion()),
            ".github/workflows/release.yml RULES_VERSION must name the ruleset OprRulesVersion.CurrentStamp says (CLAUDE.md, Versioning)");
    }
}
