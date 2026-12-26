// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.ThemeProvider.Test;

using System.Collections.Generic;
using System.Linq;
using ktsu.ThemeProvider.Analysis;
using ktsu.ThemeProvider.ImGui;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Holds the palette audit to the mapping it audits, so it samples the colors the mapper really draws.
/// </summary>
[TestClass]
public class PaletteAnalyzerTests
{
	/// <summary>
	/// The fidelity check samples each accent meaning at exactly the priorities ImGuiPaletteMapper draws
	/// it at: no priority the mapper uses is skipped, and none it never uses is checked.
	/// </summary>
	[TestMethod]
	public void AccentUsage_MatchesThePrioritiesTheMapperDraws()
	{
		Dictionary<SemanticMeaning, Priority[]> expected = ImGuiPaletteMapper.SemanticRequests.Values
			.Where(request => request.Meaning != SemanticMeaning.Neutral)
			.GroupBy(request => request.Meaning)
			.ToDictionary(group => group.Key, group => group.Select(request => request.Priority).Distinct().Order().ToArray());

		Dictionary<SemanticMeaning, Priority[]> actual = PaletteAnalyzer.AccentUsage
			.ToDictionary(usage => usage.Meaning, usage => usage.Priorities.Order().ToArray());

		CollectionAssert.AreEquivalent(expected.Keys.ToArray(), actual.Keys.ToArray(), "The audit checks different accent meanings from the ones the mapper draws");
		foreach ((SemanticMeaning meaning, Priority[] priorities) in expected)
		{
			CollectionAssert.AreEqual(
				priorities,
				actual[meaning],
				$"{meaning}: the mapper draws [{string.Join(", ", priorities)}] but the audit checks [{string.Join(", ", actual[meaning])}]");
		}
	}

	/// <summary>
	/// Buttons, headers and the active title bar are drawn from Primary at VeryLow and Low, and no slot
	/// uses Primary at Medium, so the audit must check the former and skip the latter.
	/// </summary>
	[TestMethod]
	public void AccentUsage_ChecksPrimaryWhereButtonsAndHeadersAreDrawn()
	{
		Priority[] primary = PaletteAnalyzer.AccentUsage.Single(usage => usage.Meaning == SemanticMeaning.Primary).Priorities;

		CollectionAssert.Contains(primary, Priority.VeryLow);
		CollectionAssert.Contains(primary, Priority.Low);
		CollectionAssert.DoesNotContain(primary, Priority.Medium);
	}

	/// <summary>
	/// The coverage check treats as used exactly the meanings the mapper draws from.
	/// </summary>
	[TestMethod]
	public void MapperUsedMeanings_MatchesTheMeaningsTheMapperDraws() =>
		CollectionAssert.AreEquivalent(
			ImGuiPaletteMapper.SemanticRequests.Values.Select(request => request.Meaning).Distinct().ToArray(),
			PaletteAnalyzer.MapperUsedMeanings);
}
