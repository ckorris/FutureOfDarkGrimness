using System.Text.Json;
using FDG.ArmyBuilding;
using FDG.Rules.Serialization;
using FDG.SaveLoad;

namespace FdgRaylib.Cli;

/// <summary>
/// The `--build-list` dev flag: compile an army from a short hand-written spec against a BUNDLED book, with the
/// same compiler and validators the Army Forge runs, and write the `.fdgarmy` it would save. For authoring the
/// shipped sample lists (`armies/GDF`, `armies/AoF`) without clicking each one together.
///
/// <para>Spec (JSON): <c>book</c> = the bundled book's file stem ("AoF-Ogres"); <c>file</c> = where to write;
/// <c>name</c> (default: the book's name); <c>points</c>; <c>units</c>, each with <c>unit</c> (roster name),
/// optional <c>models</c>, <c>id</c>, <c>joins</c> (a Hero's host id), <c>combineWith</c> (on the SECOND copy only: the first copy's id, which is also the id a Hero joins)
/// and <c>picks</c>. A pick is "S.O" or "S.OxN": the S-th upgrade section of that roster unit and its O-th
/// option, both 1-based in book order, N applications for a counted section.</para>
/// </summary>
public static class ArmyListSpec
{
    public sealed class Spec
    {
        public string Book { get; set; } = string.Empty;
        public string File { get; set; } = string.Empty;
        public string? Name { get; set; }
        public int Points { get; set; }
        public List<UnitSpec> Units { get; set; } = new();
    }

    public sealed class UnitSpec
    {
        public string Unit { get; set; } = string.Empty;
        public int? Models { get; set; }
        public string? Id { get; set; }
        public string? Joins { get; set; }
        public string? CombineWith { get; set; }
        public List<string> Picks { get; set; } = new();
    }

    public sealed class Result
    {
        public List<string> Lines { get; } = new();
        public List<string> Errors { get; } = new();
        public List<string> Warnings { get; } = new();
        public BuiltArmyFile? Army { get; set; }
        public string OutPath { get; set; } = string.Empty;
    }

    public static Spec Read(string path) =>
        JsonSerializer.Deserialize<Spec>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        }) ?? throw new InvalidDataException($"{path}: not a list spec");

    public static Result Build(Spec spec, string booksDir)
    {
        var result = new Result { OutPath = spec.File };
        string bookPath = Path.Combine(booksDir, spec.Book + BookFile.EXTENSION_WITH_PERIOD);
        if (!File.Exists(bookPath)) { result.Errors.Add($"no bundled book '{spec.Book}'"); return result; }
        BookFile book = JsonSerializer.Deserialize<BookFile>(File.ReadAllText(bookPath), RuleJson.Options)!;

        var list = new BuilderList { Name = spec.Name ?? book.Name, BookName = book.Name, PointsLimit = spec.Points };
        foreach (UnitSpec us in spec.Units)
        {
            List<RosterUnit> named = book.Units.Where(u => u.Name == us.Unit).ToList();
            if (named.Count != 1)
            {
                result.Errors.Add($"'{us.Unit}': {named.Count} roster units with that name");
                continue;
            }
            RosterUnit roster = named[0];
            var unit = new BuilderUnit
            {
                RosterUnitId = roster.Id, ModelCount = us.Models ?? roster.BaseModelCount, Id = us.Id,
                JoinsUnitId = us.Joins, CombinedWithId = us.CombineWith,
            };
            foreach (string pick in us.Picks)
            {
                string[] countSplit = pick.Split('x');
                string[] parts = countSplit[0].Split('.');
                int count = 1;
                if (parts.Length != 2 || !int.TryParse(parts[0], out int s) || !int.TryParse(parts[1], out int o)
                    || (countSplit.Length > 1 && !int.TryParse(countSplit[1], out count))
                    || s < 1 || s > roster.Sections.Count || o < 1 || o > roster.Sections[s - 1].Options.Count || count < 1)
                {
                    result.Errors.Add($"'{us.Unit}': pick '{pick}' does not name a section and option of this unit");
                    continue;
                }
                UpgradeSection section = roster.Sections[s - 1];
                unit.Choices.Add(new UpgradeChoice { SectionId = section.Id, OptionId = section.Options[o - 1].Id, Count = count });
            }
            list.Units.Add(unit);
        }
        foreach (BuilderUnit unit in list.Units)
        {
            if (unit.JoinsUnitId != null && list.Units.All(u => u.Id != unit.JoinsUnitId))
                result.Errors.Add($"joins '{unit.JoinsUnitId}': no unit has that id");
            if (unit.CombinedWithId != null && list.Units.All(u => u.Id != unit.CombinedWithId))
                result.Errors.Add($"combineWith '{unit.CombinedWithId}': no unit has that id");
        }
        if (result.Errors.Count > 0) return result;

        BuiltArmyFile army = ListCompiler.Compile(book, list);
        foreach (ListIssue issue in ListValidator.Validate(book, list, army))
            (issue.Severity == ListIssueSeverity.Error ? result.Errors : result.Warnings).Add(issue.Message);
        foreach (string warning in ForceOrgValidator.Validate(army))
            if (!result.Errors.Contains(warning) && !result.Warnings.Contains(warning)) result.Warnings.Add(warning);
        int floor = spec.Points - spec.Points * Rendering.BotArmyPicker.BandPercentUnderLimit / 100;
        if (army.TotalPoints < floor)
            result.Warnings.Add($"Under the Random Army band: {army.TotalPoints} pts, the band starts at {floor}.");

        result.Lines.Add($"== {Path.GetFileName(spec.File)}: \"{army.Name}\" ({book.Name}, {book.GameSystem}, {book.Version}) "
            + $"{army.TotalPoints} / {spec.Points} pts, {army.Units.Count} units, "
            + $"{army.Units.Count(ForceOrgValidator.IsHero)} heroes, {army.Units.Sum(u => u.ModelCount)} models");
        foreach (UnitFileEntry unit in army.Units)
        {
            string weapons = string.Join(", ", unit.Weapons.Select(w =>
                $"{(w.Quantity > 1 ? w.Quantity + "x " : "")}{w.Name} ({(w.RangeInches > 0 ? w.RangeInches + "\", " : "")}A{w.Attacks}"
                + $"{(w.ArmorPenetration > 0 ? ", AP" + w.ArmorPenetration : "")}"
                + $"{string.Concat(w.SpecialRules.Select(r => ", " + Rule(r)))})"));
            result.Lines.Add($"   {unit.PointCost,4} {unit.Name} [{unit.ModelCount}] Q{unit.Quality}+ D{unit.Defense}+"
                + $"{(unit.JoinsUnitId != null ? " joins " + unit.JoinsUnitId : "")} | {weapons} | "
                + string.Join(", ", unit.SpecialRules.Select(Rule)));
        }
        result.Army = army;
        return result;
    }

    private static string Rule(SpecialRuleEntry rule) => rule.PrintableName;
}
