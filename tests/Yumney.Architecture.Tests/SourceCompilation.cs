using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SmartSolutionsLab.Yumney.Architecture.Tests;

/// <summary>
/// Builds one Roslyn compilation per <c>src/</c> project so rule tests can ask
/// semantic questions (which method does this syntax bind to?) that a regex
/// over the source text cannot answer reliably.
/// </summary>
internal static class SourceCompilation
{
	private static readonly CSharpParseOptions ParseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);

	private static readonly Lazy<IReadOnlyList<MetadataReference>> References = new(LoadReferences);

	public static IEnumerable<CSharpCompilation> ProjectsContaining(string marker)
	{
		foreach (var projectDirectory in Directory.EnumerateDirectories(SolutionRoot.Src))
		{
			if (!Directory.EnumerateFiles(projectDirectory, "*.csproj").Any()) continue;

			List<string> sourceFiles =
			[
				.. Directory.EnumerateFiles(projectDirectory, "*.cs", SearchOption.AllDirectories)
					.Where(path => !IsBuildOutput(path) || path.EndsWith(".GlobalUsings.g.cs", StringComparison.Ordinal)),
			];
			if (!sourceFiles.Any(path => File.ReadAllText(path).Contains(marker, StringComparison.Ordinal))) continue;

			var trees = sourceFiles.Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), ParseOptions, path));
			yield return CSharpCompilation.Create(
				Path.GetFileName(projectDirectory),
				trees,
				References.Value,
				new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
		}
	}

	private static bool IsBuildOutput(string path)
	{
		var normalized = path.Replace('\\', '/');
		return normalized.Contains("/obj/", StringComparison.Ordinal) || normalized.Contains("/bin/", StringComparison.Ordinal);
	}

	private static IReadOnlyList<MetadataReference> LoadReferences()
	{
		var trustedPlatform = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
			.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

		// Modules the test project does not reference (e.g. *.Extraction) are picked up from their own build output.
		var outputFolder = Path.GetRelativePath(SolutionRoot.Path, AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).Split(Path.DirectorySeparatorChar)[^3..];
		var siblingOutputs = Directory.EnumerateDirectories(SolutionRoot.Src)
			.Select(projectDirectory => Path.Combine([projectDirectory, .. outputFolder]))
			.Where(Directory.Exists)
			.SelectMany(directory => Directory.EnumerateFiles(directory, "*.dll"));

		return
		[
			.. trustedPlatform.Concat(siblingOutputs)
				.DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
				.Select(path => MetadataReference.CreateFromFile(path)),
		];
	}
}
