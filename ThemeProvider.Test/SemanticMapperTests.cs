// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.ThemeProvider.Test;

using System;
using System.Collections.Generic;
using ktsu.Semantics.Color;
using ktsu.ThemeProvider;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Verifies the priority-to-lightness contract of <see cref="SemanticColorMapper.MakeCompletePalette"/>.
/// <para>
/// In-gamut guarantees are asserted across the whole catalog by
/// <see cref="SemanticColorMapperEdgeCaseTests.MakeCompletePalette_ForEveryTheme_StaysInGamut"/>;
/// this class covers the ordering guarantee instead.
/// </para>
/// </summary>
[TestClass]
public class SemanticMapperTests
{
	/// <summary>
	/// The mapper targets a strictly increasing lightness per priority level, but Oklab-to-linear
	/// round-trips leave floating-point residuals (~1e-12), so an epsilon guards the comparison.
	/// </summary>
	private const double LightnessEpsilon = 1e-9;

	/// <summary>
	/// Across every registered theme, Oklab lightness must move monotonically as Priority rises
	/// from VeryLow to VeryHigh — upward for dark themes, downward for light ones. This is the
	/// visual-hierarchy guarantee the whole priority system rests on.
	/// </summary>
	[TestMethod]
	public void CompletePalette_LightnessIsMonotonicInPriority()
	{
		// Enum.GetValues returns values in ascending numeric order (VeryLow=0 … VeryHigh=6).
		Priority[] priorities = Enum.GetValues<Priority>();

		foreach (ThemeRegistry.ThemeInfo info in ThemeRegistry.AllThemes)
		{
			ISemanticTheme theme = info.CreateInstance();
			IReadOnlyDictionary<SemanticColorRequest, Color> palette =
				SemanticColorMapper.MakeCompletePalette(theme);

			foreach (SemanticMeaning meaning in theme.SemanticMapping.Keys)
			{
				AssertMonotonic(info.Name, theme.IsDarkTheme, meaning, priorities, palette);
			}
		}
	}

	private static void AssertMonotonic(
		string themeName,
		bool isDarkTheme,
		SemanticMeaning meaning,
		Priority[] priorities,
		IReadOnlyDictionary<SemanticColorRequest, Color> palette)
	{
		double? previous = null;

		foreach (Priority priority in priorities)
		{
			if (!palette.TryGetValue(new SemanticColorRequest(meaning, priority), out Color color))
			{
				continue;
			}

			double lightness = color.ToOklab().L;

			if (previous is { } previousLightness)
			{
				string detail =
					$"{themeName}: lightness moved the wrong way ({previousLightness:F6} → {lightness:F6}) " +
					$"for {meaning} at {priority}";

				if (isDarkTheme)
				{
					Assert.IsGreaterThanOrEqualTo(previousLightness - LightnessEpsilon, lightness, detail);
				}
				else
				{
					Assert.IsLessThanOrEqualTo(previousLightness + LightnessEpsilon, lightness, detail);
				}
			}

			previous = lightness;
		}
	}

	/// <summary>
	/// The lowest and highest priority of a meaning must actually differ, otherwise the ramp is flat
	/// and priority carries no visual information.
	/// </summary>
	[TestMethod]
	public void CompletePalette_PriorityRampSpansARange()
	{
		foreach (ThemeRegistry.ThemeInfo info in ThemeRegistry.AllThemes)
		{
			ISemanticTheme theme = info.CreateInstance();
			IReadOnlyDictionary<SemanticColorRequest, Color> palette =
				SemanticColorMapper.MakeCompletePalette(theme);

			double lowest = palette[new(SemanticMeaning.Neutral, Priority.VeryLow)].ToOklab().L;
			double highest = palette[new(SemanticMeaning.Neutral, Priority.VeryHigh)].ToOklab().L;

			Assert.AreNotEqual(
				lowest,
				highest,
				LightnessEpsilon,
				$"{info.Name}: neutral ramp is flat across priorities");
		}
	}

	/// <summary>
	/// How far a mapped color's lightness may sit from its target and still count as having hit it.
	/// </summary>
	private const double TargetTolerance = 1e-3;

	/// <summary>
	/// How close to 0 or 1 a linear channel must be for the color to count as clamped to the gamut edge.
	/// </summary>
	private const double GamutEdgeTolerance = 1e-6;

	/// <summary>
	/// <see cref="SemanticColorMapper.GetTargetLightness"/> reports the lightness the mapper actually
	/// aims for: for every theme, meaning and priority, the mapped color has that lightness unless it
	/// was clamped at the sRGB gamut edge on the way.
	/// </summary>
	[TestMethod]
	public void GetTargetLightness_MatchesCompletePalette_WhereverTheColorIsInGamut()
	{
		foreach (ThemeRegistry.ThemeInfo info in ThemeRegistry.AllThemes)
		{
			ISemanticTheme theme = info.CreateInstance();
			IReadOnlyDictionary<SemanticColorRequest, Color> palette =
				SemanticColorMapper.MakeCompletePalette(theme);

			foreach (KeyValuePair<SemanticColorRequest, Color> entry in palette)
			{
				if (TouchesGamutEdge(entry.Value))
				{
					continue;
				}

				double target = SemanticColorMapper.GetTargetLightness(theme, entry.Key);
				double actual = entry.Value.ToOklab().L;

				Assert.AreEqual(
					target,
					actual,
					TargetTolerance,
					$"{info.Name}: {entry.Key.Meaning}/{entry.Key.Priority} targets {target:F4} but maps to {actual:F4}");
			}
		}
	}

	/// <summary>
	/// Non-neutral meanings aim at 20-82% of the theme's lightness range, so their extremes sit inside it,
	/// while Neutral spans the whole range.
	/// </summary>
	[TestMethod]
	public void GetTargetLightness_NonNeutralUsesTheMiddleOfTheRange_NeutralUsesAllOfIt()
	{
		Themes.Catppuccin.Mocha theme = new();
		double min = double.MaxValue;
		double max = double.MinValue;
		foreach (System.Collections.ObjectModel.Collection<Color> colors in theme.SemanticMapping.Values)
		{
			foreach (Color color in colors)
			{
				double l = color.ToOklab().L;
				min = Math.Min(min, l);
				max = Math.Max(max, l);
			}
		}

		double range = max - min;

		Assert.AreEqual(min, SemanticColorMapper.GetTargetLightness(theme, new(SemanticMeaning.Neutral, Priority.VeryLow)), LightnessEpsilon);
		Assert.AreEqual(max, SemanticColorMapper.GetTargetLightness(theme, new(SemanticMeaning.Neutral, Priority.VeryHigh)), LightnessEpsilon);
		Assert.AreEqual(min + (range * 0.20), SemanticColorMapper.GetTargetLightness(theme, new(SemanticMeaning.Primary, Priority.VeryLow)), LightnessEpsilon);
		Assert.AreEqual(min + (range * 0.82), SemanticColorMapper.GetTargetLightness(theme, new(SemanticMeaning.Primary, Priority.VeryHigh)), LightnessEpsilon);
	}

	[TestMethod]
	public void GetTargetLightness_NullTheme_Throws() =>
		Assert.ThrowsExactly<ArgumentNullException>(
			() => SemanticColorMapper.GetTargetLightness(null!, new(SemanticMeaning.Neutral, Priority.Medium)));

	private static bool TouchesGamutEdge(Color color) =>
		IsAtEdge(color.R) || IsAtEdge(color.G) || IsAtEdge(color.B);

	private static bool IsAtEdge(double channel) =>
		channel is <= GamutEdgeTolerance or >= 1.0 - GamutEdgeTolerance;
}
