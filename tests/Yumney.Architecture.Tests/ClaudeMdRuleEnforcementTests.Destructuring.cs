using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace SmartSolutionsLab.Yumney.Architecture.Tests;

/// <summary>
/// Deconstruction binds by position, so reordering two same-typed fields of a
/// record still compiles and silently swaps values at every destructuring site.
/// CLAUDE.md therefore requires destructured loop variables to carry the names
/// of the <c>Deconstruct</c> parameters they bind to; a reorder then shows up
/// here as a name mismatch instead of as wrong data at runtime.
/// </summary>
public partial class ClaudeMdRuleEnforcementTests
{
	private const string IdentifierSuffix = "Identifier";

	[Fact]
	public void NoForeachDestructuring_NamesVariablesDifferentlyThanTheBoundDeconstructParameters()
	{
		var violations = SourceCompilation.ProjectsContaining("foreach (var (")
			.SelectMany(FindMisnamedForeachDestructurings)
			.ToList();

		violations.Should().BeEmpty(
			"Destructured loop variables must be named after the Deconstruct parameters they bind to (camelCase field name, "
			+ "or without the `Identifier` suffix), in declaration order, per CLAUDE.md (\"Prefer destructuring loop variables\"). "
			+ "A mismatch usually means the record's fields were reordered and the values are now silently swapped. Offenders:{0}{1}",
			Environment.NewLine,
			string.Join(Environment.NewLine, violations.Select(violation => $"  {violation}")));
	}

	private static IEnumerable<string> FindMisnamedForeachDestructurings(CSharpCompilation compilation)
	{
		foreach (var tree in compilation.SyntaxTrees.Where(tree => IsTrackedSourceFile(tree.FilePath)))
		{
			var loops = tree.GetRoot().DescendantNodes().OfType<ForEachVariableStatementSyntax>().ToList();
			if (loops.Count == 0) continue;

			var model = compilation.GetSemanticModel(tree);
			foreach (var loop in loops)
			{
				var mismatch = FindMismatch(model, loop);
				if (mismatch is null) continue;

				var line = loop.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
				yield return $"{Path.GetRelativePath(SolutionRoot.Path, tree.FilePath)}:{line}  {mismatch}";
			}
		}
	}

	private static string? FindMismatch(SemanticModel model, ForEachVariableStatementSyntax loop)
	{
		if (loop.Variable is not DeclarationExpressionSyntax { Designation: ParenthesizedVariableDesignationSyntax designation }) return null;

		var method = model.GetDeconstructionInfo(loop).Method;
		if (method is null || !IsDeclaredInSolution(method)) return null;

		var parameters = method.IsExtensionMethod && method.ReducedFrom is null ? method.Parameters.Skip(1).ToList() : [.. method.Parameters];
		if (parameters.Count != designation.Variables.Count) return null;

		var allMatch = designation.Variables
			.Zip(parameters, (variable, parameter) => variable is not SingleVariableDesignationSyntax single
				|| NamesMatch(single.Identifier.ValueText, parameter.Name))
			.All(matches => matches);
		if (allMatch) return null;

		var expected = string.Join(", ", parameters.Select(parameter => parameter.Name));
		return $"{designation} binds {method.ContainingType.Name}.Deconstruct({expected})";
	}

	private static bool IsDeclaredInSolution(IMethodSymbol method) =>
		method.ContainingAssembly?.Name.StartsWith("Yumney", StringComparison.Ordinal) == true;

	private static bool NamesMatch(string variable, string parameter)
	{
		var camelParameter = char.ToLowerInvariant(parameter[0]) + parameter[1..];
		if (variable == camelParameter) return true;

		return camelParameter.EndsWith(IdentifierSuffix, StringComparison.Ordinal)
			&& variable == camelParameter[..^IdentifierSuffix.Length];
	}
}
