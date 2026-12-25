// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.ThemeProvider.Test;

using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using Hexa.NET.ImGui;
using ktsu.Semantics.Color;
using ktsu.ThemeProvider.ImGui;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Holds the ThemeProvider.ImGui package README, which is what NuGet shows for the package, to the
/// mapper it documents.
/// </summary>
[TestClass]
public partial class ImGuiReadmeTests
{
	private const string ReadmeFileName = "ImGuiPackageReadme.md";

	/// <summary>
	/// The mapping table has at least this many rows, so a table rewritten in another format fails
	/// rather than passing with nothing checked.
	/// </summary>
	private const int MinimumDocumentedRows = 5;

	[GeneratedRegex(@"^\|\s*`ImGuiCol\.(?<slot>\w+)`\s*\|\s*(?<row>[^|]*?)\s*\|\s*$", RegexOptions.Multiline)]
	private static partial Regex TableRowPattern();

	[GeneratedRegex(@"^(?<meaning>\w+) / (?<priority>\w+)$")]
	private static partial Regex MappingPattern();

	/// <summary>
	/// Every row of the README's Semantic Mappings table names the meaning and priority the mapper
	/// really draws that ImGui color from, in every built-in theme.
	/// </summary>
	[TestMethod]
	public void SemanticMappingsTable_MatchesImGuiPaletteMapper()
	{
		List<(ImGuiCol Slot, SemanticColorRequest Request)> rows = ReadDocumentedMappings();

		Assert.IsGreaterThanOrEqualTo(MinimumDocumentedRows, rows.Count, $"{ReadmeFileName} documents too few mappings");

		ImGuiPaletteMapper mapper = new();
		foreach (ThemeRegistry.ThemeInfo info in ThemeRegistry.AllThemes)
		{
			ISemanticTheme theme = info.CreateInstance();
			IReadOnlyDictionary<ImGuiCol, Vector4> mapped = mapper.MapTheme(theme);
			IReadOnlyDictionary<SemanticColorRequest, Color> palette = SemanticColorMapper.MakeCompletePalette(theme);

			foreach ((ImGuiCol slot, SemanticColorRequest request) in rows)
			{
				Vector4 expected = palette[request].ToSrgbVector4();

				Assert.AreEqual(
					expected,
					mapped[slot],
					$"{info.Name}: the README maps ImGuiCol.{slot} to {request.Meaning} / {request.Priority}, but the mapper does not");
			}
		}
	}

	private static List<(ImGuiCol Slot, SemanticColorRequest Request)> ReadDocumentedMappings()
	{
		string readme = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, ReadmeFileName));
		List<(ImGuiCol, SemanticColorRequest)> rows = [];

		foreach (Match row in TableRowPattern().Matches(readme))
		{
			string slotName = row.Groups["slot"].Value;
			string mapping = row.Groups["row"].Value;

			Assert.IsTrue(Enum.TryParse(slotName, out ImGuiCol slot), $"{ReadmeFileName}: ImGuiCol.{slotName} does not exist");

			Match parts = MappingPattern().Match(mapping);
			Assert.IsTrue(parts.Success, $"{ReadmeFileName}: '{mapping}' for ImGuiCol.{slotName} is not 'Meaning / Priority'");
			Assert.IsTrue(
				Enum.TryParse(parts.Groups["meaning"].Value, out SemanticMeaning meaning),
				$"{ReadmeFileName}: '{parts.Groups["meaning"].Value}' is not a SemanticMeaning");
			Assert.IsTrue(
				Enum.TryParse(parts.Groups["priority"].Value, out Priority priority),
				$"{ReadmeFileName}: '{parts.Groups["priority"].Value}' is not a Priority");

			rows.Add((slot, new SemanticColorRequest(meaning, priority)));
		}

		return rows;
	}
}
