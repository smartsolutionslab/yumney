using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace SmartSolutionsLab.Yumney.Architecture.Tests;

/// <summary>
/// Keeps the project map in the root CLAUDE.md honest. Claude reads that map at the start of every
/// session, so a missing project stays invisible to it and a stale one sends it looking for code that
/// is not there. Brace groups with commas expand (<c>Yumney.Users.{Domain,Api}</c>); brace groups
/// without one are placeholders (<c>Yumney.{Module}.Api</c>) and are ignored.
/// </summary>
#pragma warning disable SA1601
public partial class ProjectMapTests
#pragma warning restore SA1601
{
	private static readonly string ClaudeMdPath = Path.Combine(SolutionRoot.Path, "CLAUDE.md");

	[Fact]
	public void EveryProjectInTheSolution_IsListedInRootClaudeMd()
	{
		var listed = ListedProjects();

		var missing = ProjectDirectories()
			.Where(project => !listed.Contains(project))
			.Order()
			.ToList();

		missing.Should().BeEmpty(
			"every project under src/ and tests/ must appear in the project map of the root CLAUDE.md, so Claude knows it exists. "
			+ "Add a line with a one-sentence purpose for:{0}{1}",
			Environment.NewLine,
			string.Join(Environment.NewLine, missing.Select(project => $"  {project}")));
	}

	[Fact]
	public void EveryProjectListedInRootClaudeMd_ExistsInTheSolution()
	{
		var existing = ProjectDirectories().ToHashSet(StringComparer.Ordinal);

		var stale = ListedProjects()
			.Where(project => !existing.Contains(project))
			.Order()
			.ToList();

		stale.Should().BeEmpty(
			"the root CLAUDE.md names projects that do not exist under src/ or tests/. Remove or rename:{0}{1}",
			Environment.NewLine,
			string.Join(Environment.NewLine, stale.Select(project => $"  {project}")));
	}

	private static IEnumerable<string> ProjectDirectories() =>
		new[] { SolutionRoot.Src, SolutionRoot.Tests }
			.SelectMany(Directory.EnumerateDirectories)
			.Where(directory => Directory.EnumerateFiles(directory, "*.csproj").Any())
			.Select(Path.GetFileName)
			.OfType<string>();

	private static HashSet<string> ListedProjects()
	{
		var content = File.ReadAllText(ClaudeMdPath);
		return ProjectTokenPattern().Matches(content)
			.Select(match => match.Value.TrimEnd('.'))
			.Where(token => !HasPlaceholder(token))
			.SelectMany(ExpandBraces)
			.ToHashSet(StringComparer.Ordinal);
	}

	private static bool HasPlaceholder(string token) =>
		BraceGroupPattern().Matches(token).Any(group => !group.Value.Contains(','));

	private static IEnumerable<string> ExpandBraces(string token)
	{
		var group = BraceGroupPattern().Match(token);
		if (!group.Success) return [token];

		var prefix = token[..group.Index];
		var suffix = token[(group.Index + group.Length)..];
		return group.Groups["options"].Value
			.Split(',', StringSplitOptions.TrimEntries)
			.SelectMany(option => ExpandBraces(prefix + option + suffix));
	}

	// "Yumney." not preceded by a word character or dot, so namespaces like SmartSolutionsLab.Yumney.X don't count.
	[GeneratedRegex(@"(?<![\w.])Yumney\.(?:[A-Za-z]+|\{[^}]*\})(?:\.(?:[A-Za-z]+|\{[^}]*\}))*")]
	private static partial Regex ProjectTokenPattern();

	[GeneratedRegex(@"\{(?<options>[^}]*)\}")]
	private static partial Regex BraceGroupPattern();
}
