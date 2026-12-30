// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.ThemeProvider;

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ktsu.Semantics.Color;

/// <summary>
/// Maps semantic color requests to actual colors using a global lightness-based priority system.
/// All colors with the same priority across different semantic meanings will have similar lightness levels.
/// </summary>
public static class SemanticColorMapper
{
	/// <summary>
	/// Maps a collection of semantic color requests to actual colors using the provided theme.
	/// Returns a complete mapping for all priority levels of the semantic meanings that were requested.
	/// Uses a global lightness range divided by priority levels to ensure consistent visual hierarchy.
	/// </summary>
	/// <param name="requests">The collection of semantic color requests to map</param>
	/// <param name="theme">The semantic theme providing available colors for each meaning</param>
	/// <returns>A dictionary mapping each request to its assigned color, including all priority levels for the requested semantic meanings</returns>
	public static IReadOnlyDictionary<SemanticColorRequest, Color> MapColors(
		IEnumerable<SemanticColorRequest> requests,
		ISemanticTheme theme)
	{
		Ensure.NotNull(requests);
		Ensure.NotNull(theme);

		// SemanticMapping is read many times below, and a built-in theme builds a fresh dictionary on every read.
		theme = ThemeSnapshot.Of(theme);

		List<SemanticColorRequest> requestsList = [.. requests];
		if (requestsList.Count == 0)
		{
			return new Dictionary<SemanticColorRequest, Color>();
		}

		// Calculate the global lightness range for use by all semantics
		(double globalMinLightness, double globalMaxLightness) = CalculateGlobalLightnessRange(theme);

		// Always use ALL possible priority levels for consistent mapping
#if NET5_0_OR_GREATER
		Priority[] allPriorities = Enum.GetValues<Priority>();
#else
		Priority[] allPriorities = (Priority[])Enum.GetValues(typeof(Priority));
#endif

		Dictionary<SemanticColorRequest, Color> result = [];

		// Get all unique semantic meanings from the requests
		HashSet<SemanticMeaning> requestedMeanings = [.. requestsList.Select(r => r.Meaning)];

		// Generate complete mappings for all priority levels of each requested semantic meaning
		foreach (SemanticMeaning meaning in requestedMeanings)
		{
			// Get available colors for this semantic meaning
			if (!theme.SemanticMapping.TryGetValue(meaning, out Collection<Color>? availableColors) ||
				availableColors.Count == 0)
			{
				continue; // Skip if no colors available for this meaning
			}

			// Generate colors for ALL priority levels for this semantic meaning
			foreach (Priority priority in allPriorities)
			{
				SemanticColorRequest fullRequest = new(meaning, priority);

				// Calculate target lightness based on whether this is neutral or non-neutral
				double targetLightness = CalculateTargetLightnessForSemantic(
					priority, meaning, globalMinLightness, globalMaxLightness, theme.IsDarkTheme);

				// Generate the color using interpolation/extrapolation
				Color color = InterpolateToTargetLightness(availableColors, targetLightness);

				result[fullRequest] = color;
			}
		}

		return result;
	}

	/// <summary>
	/// Generates a complete palette containing all possible combinations of semantic meanings and priorities from the theme.
	/// This provides every color that can be requested from the theme, useful for theme exploration, previews, and pre-generation.
	/// </summary>
	/// <param name="theme">The semantic theme to generate the complete palette from</param>
	/// <returns>A dictionary mapping every possible semantic color request to its assigned color</returns>
	/// <exception cref="ArgumentException">
	/// The theme has no <see cref="SemanticMeaning.Neutral"/> colors.
	/// </exception>
	public static IReadOnlyDictionary<SemanticColorRequest, Color> MakeCompletePalette(ISemanticTheme theme)
	{
		Ensure.NotNull(theme);

		// Read SemanticMapping once for the whole palette, including the MapColors call below.
		theme = ThemeSnapshot.Of(theme);

		// Text, window backgrounds and every other surface color come from the neutrals. Without them a
		// palette mapper silently leaves those slots to the toolkit's defaults under an otherwise themed UI,
		// so the theme is refused here, where every IPaletteMapper passes, rather than only in
		// SemanticPalette.
		if (!theme.SemanticMapping.TryGetValue(SemanticMeaning.Neutral, out Collection<Color>? neutrals) ||
			neutrals.Count == 0)
		{
			throw new ArgumentException(
				$"The theme has no {nameof(SemanticMeaning.Neutral)} colors; a palette needs at least one neutral color.",
				nameof(theme));
		}

		// Get all available semantic meanings from the theme
		HashSet<SemanticMeaning> availableMeanings = [.. theme.SemanticMapping.Keys];

		// Get all possible priorities
#if NET5_0_OR_GREATER
		Priority[] allPriorities = Enum.GetValues<Priority>();
#else
		Priority[] allPriorities = (Priority[])Enum.GetValues(typeof(Priority));
#endif

		// Generate requests for all combinations of meanings and priorities
		List<SemanticColorRequest> allPossibleRequests = [];
		foreach (SemanticMeaning meaning in availableMeanings)
		{
			foreach (Priority priority in allPriorities)
			{
				allPossibleRequests.Add(new SemanticColorRequest(meaning, priority));
			}
		}

		// Use the existing MapColors method to generate the complete palette
		// This ensures consistency with individual color requests
		return MapColors(allPossibleRequests, theme);
	}

	/// <summary>
	/// Gets the Oklab lightness that <see cref="MapColors"/> and <see cref="MakeCompletePalette"/> aim for
	/// when they resolve <paramref name="request"/> against <paramref name="theme"/>.
	/// Neutral requests spread across the theme's full lightness range; every other meaning uses 20-82% of it.
	/// The mapped color has this lightness unless reaching it would leave the sRGB gamut.
	/// </summary>
	/// <param name="theme">The semantic theme the request would be resolved against</param>
	/// <param name="request">The semantic meaning and priority to get the target lightness of</param>
	/// <returns>The target Oklab lightness, between 0 and 1</returns>
	public static double GetTargetLightness(ISemanticTheme theme, SemanticColorRequest request)
	{
		Ensure.NotNull(theme);

		theme = ThemeSnapshot.Of(theme);

		(double globalMinLightness, double globalMaxLightness) = CalculateGlobalLightnessRange(theme);

		return CalculateTargetLightnessForSemantic(
			request.Priority, request.Meaning, globalMinLightness, globalMaxLightness, theme.IsDarkTheme);
	}

	/// <summary>
	/// Calculates the lightness range across all available semantics in the theme.
	/// This range will be used as the basis for all semantic color mappings.
	/// </summary>
	private static (double min, double max) CalculateGlobalLightnessRange(ISemanticTheme theme)
	{
		double globalMin = double.MaxValue;
		double globalMax = double.MinValue;

		foreach (Collection<Color> colors in theme.SemanticMapping.Values)
		{
			for (int i = 0; i < colors.Count; i++)
			{
				double l = colors[i].ToOklab().L;
				if (l < globalMin)
				{
					globalMin = l;
				}
				if (l > globalMax)
				{
					globalMax = l;
				}
			}
		}

		// Ensure we have a valid range. The seeds are deliberately inverted, so they stay crossed
		// unless at least one lightness value was observed.
		if (globalMin > globalMax)
		{
			return (0.0, 1.0); // Fallback range
		}

		return (globalMin, globalMax);
	}

	/// <summary>
	/// Calculates the target lightness for a specific semantic meaning and priority.
	/// Neutral semantics use the full global range, while non-neutral semantics use 20-82% of it.
	/// </summary>
	private static double CalculateTargetLightnessForSemantic(
		Priority priority,
		SemanticMeaning meaning,
		double globalMinLightness,
		double globalMaxLightness,
		bool isDarkTheme)
	{
		// Get all priorities and find the position of the current priority
#if NET5_0_OR_GREATER
		Priority[] allPriorities = Enum.GetValues<Priority>();
#else
		Priority[] allPriorities = (Priority[])Enum.GetValues(typeof(Priority));
#endif
		int priorityIndex = Array.IndexOf(allPriorities, priority);

		if (allPriorities.Length == 1)
		{
			return (globalMinLightness + globalMaxLightness) / 2.0;
		}

		// Calculate position in range (0.0 to 1.0)
		double position = priorityIndex / (double)(allPriorities.Length - 1);

		// Determine the lightness range to use
		double minLightness, maxLightness;
		if (meaning == SemanticMeaning.Neutral)
		{
			// Neutral uses the full global range
			minLightness = globalMinLightness;
			maxLightness = globalMaxLightness;
		}
		else
		{
			// Non-neutral uses 20-82% of the global range. The low floor lets accent surfaces sit far
			// enough from the brightest neutral (which body text uses) to keep text readable, and lets the
			// most-visible accent (glyphs) reach a dark enough value to contrast a light frame. Capping the
			// top below the global maximum keeps saturated source hues in gamut instead of forcing them to a
			// near-white lightness where their chroma collapses; the floor is held off pure black for the
			// same reason at the dark end.
			double globalRange = globalMaxLightness - globalMinLightness;
			double rangeStart = globalMinLightness + (globalRange * 0.20); // 20%
			double rangeEnd = globalMinLightness + (globalRange * 0.82);   // 82%

			minLightness = rangeStart;
			maxLightness = rangeEnd;
		}

		double lightnessRange = maxLightness - minLightness;

		// Calculate target lightness based on theme type
		double targetLightness;
		if (isDarkTheme)
		{
			// In dark themes, higher priority (later in enum) gets higher lightness (more visible)
			targetLightness = minLightness + (position * lightnessRange);
		}
		else
		{
			// In light themes, higher priority (later in enum) gets lower lightness (more visible)
			targetLightness = maxLightness - (position * lightnessRange);
		}

		return Math.Max(0.0, Math.Min(targetLightness, 1.0));
	}

	/// <summary>
	/// Creates a color with the target lightness by interpolating or extrapolating from available colors.
	/// Preserves hue and chroma characteristics while achieving the exact lightness needed for priority hierarchy.
	/// </summary>
	private static Color InterpolateToTargetLightness(
		Collection<Color> availableColors,
		double targetLightness)
	{
		if (availableColors.Count == 0)
		{
			throw new ArgumentException("No colors available", nameof(availableColors));
		}

		if (availableColors.Count == 1)
		{
			// Single color - extrapolate by adjusting lightness while preserving hue and chroma
			return ExtrapolateColorToLightness(availableColors[0], targetLightness);
		}

		// Multiple colors - find the best interpolation or extrapolation
		// Precompute lightness values to avoid repeated ToOklab() calls in OrderBy
		List<(Color color, double l)> colorsWithL = [.. availableColors.Select(c => (color: c, l: c.ToOklab().L)).OrderBy(t => t.l)];

		double minLightness = colorsWithL[0].l;
		double maxLightness = colorsWithL[^1].l;

		// If target is within the range, interpolate between the closest colors
		if (targetLightness >= minLightness && targetLightness <= maxLightness)
		{
			return InterpolateBetweenColors(colorsWithL, targetLightness);
		}

		// If target is outside the range, extrapolate from the closest end
		if (targetLightness < minLightness)
		{
			// Extrapolate from the darkest color
			return ExtrapolateColorToLightness(colorsWithL[0].color, targetLightness);
		}
		else
		{
			// Extrapolate from the lightest color
			return ExtrapolateColorToLightness(colorsWithL[^1].color, targetLightness);
		}
	}

	/// <summary>
	/// Extrapolates a single color to a target lightness while preserving its hue, chroma and alpha.
	/// </summary>
	internal static Color ExtrapolateColorToLightness(Color baseColor, double targetLightness)
	{
		// Work in Oklab space for perceptually uniform lightness adjustment
		Oklab baseOklab = baseColor.ToOklab();
		double clampedLightness = Math.Max(0.0, Math.Min(targetLightness, 1.0));

		// Start with the target lightness and original chroma
		Oklab targetOklab = new(
			L: clampedLightness,
			A: baseOklab.A,
			B: baseOklab.B
		);

		// Convert to Color to check if it's in gamut
		Color targetColor = Color.FromOklab(targetOklab, baseColor.A);

		if (IsInGamut(targetColor))
		{
			// Color is in gamut, use it directly (clamped to absorb the round-trip error IsInGamut tolerates)
			return targetColor.Clamp();
		}

		// Color is out of gamut, we need to find the best in-gamut color
		// by reducing chroma while maintaining the target lightness
		double originalChroma = Math.Sqrt((baseOklab.A * baseOklab.A) + (baseOklab.B * baseOklab.B));
		double hue = Math.Atan2(baseOklab.B, baseOklab.A);

		// Binary search for the maximum chroma that keeps us in gamut
		double minChroma = 0.0;
		double maxChroma = originalChroma;
		const double tolerance = 0.001;
		const int maxIterations = 20;

		// Seed the fallback with the achromatic color at the target lightness, which is in gamut for
		// every L in [0, 1]. Near L = 0 or 1 no chroma above zero is in gamut, so the search never
		// succeeds, and falling back to the out-of-gamut target would let the clamp tint it and pull
		// it off the target lightness.
		Oklab bestOklab = new(L: clampedLightness, A: 0.0, B: 0.0);

		for (int i = 0; i < maxIterations && (maxChroma - minChroma) > tolerance; i++)
		{
			double testChroma = (minChroma + maxChroma) / 2.0;

			// Create color with reduced chroma
			Oklab testOklab = new(
				L: clampedLightness,
				A: testChroma * Math.Cos(hue),
				B: testChroma * Math.Sin(hue)
			);

			Color testColor = Color.FromOklab(testOklab, baseColor.A);

			if (IsInGamut(testColor))
			{
				// This chroma works, try higher
				minChroma = testChroma;
				bestOklab = testOklab;
			}
			else
			{
				// This chroma is too high, try lower
				maxChroma = testChroma;
			}
		}

		// Convert the best in-gamut color to the final Color, clamping away the tolerated round-trip error
		return Color.FromOklab(bestOklab, baseColor.A).Clamp();
	}

	/// <summary>
	/// How far outside [0, 1] a linear channel may stray and still count as in gamut. An Oklab round
	/// trip of an in-gamut color leaves error on the order of 1e-7, so an exact bounds check would
	/// misclassify colors like pure sRGB red as out of gamut and needlessly reduce their chroma.
	/// </summary>
	private const double GamutTolerance = 1e-6;

	/// <summary>
	/// Determines whether every linear channel of <paramref name="color"/> lies within the sRGB gamut,
	/// allowing <see cref="GamutTolerance"/> of floating-point error.
	/// </summary>
	private static bool IsInGamut(Color color) =>
		IsChannelInGamut(color.R) && IsChannelInGamut(color.G) && IsChannelInGamut(color.B);

	private static bool IsChannelInGamut(double channel) =>
		channel is >= -GamutTolerance and <= 1.0 + GamutTolerance;

	/// <summary>
	/// Interpolates between colors in a sorted list to achieve a target lightness.
	/// </summary>
	private static Color InterpolateBetweenColors(List<(Color color, double l)> sortedColors, double targetLightness)
	{
		// Find the two colors that bracket the target lightness
		(Color color, double l) lower = sortedColors[0];
		(Color color, double l) upper = sortedColors[^1];

		for (int i = 0; i < sortedColors.Count - 1; i++)
		{
			if (targetLightness >= sortedColors[i].l && targetLightness <= sortedColors[i + 1].l)
			{
				lower = sortedColors[i];
				upper = sortedColors[i + 1];
				break;
			}
		}

		// Calculate interpolation factor
		double lightnessRange = upper.l - lower.l;
		double t = lightnessRange == 0 ? 0.5 : (targetLightness - lower.l) / lightnessRange;
		t = Math.Max(0.0, Math.Min(t, 1.0));

		// Interpolate in Oklab space, straight rather than premultiplied. Color.MixOklab weights each
		// end's L, a and b by its alpha, so with unequal alphas the mix misses targetLightness (and a
		// fully transparent end contributes no lightness at all). Lerp L/a/b and alpha separately.
		Oklab lowerOklab = lower.color.ToOklab();
		Oklab upperOklab = upper.color.ToOklab();
		Color interpolated = Color.FromOklab(
			new Oklab(
				L: Lerp(lowerOklab.L, upperOklab.L, t),
				A: Lerp(lowerOklab.A, upperOklab.A, t),
				B: Lerp(lowerOklab.B, upperOklab.B, t)),
			Lerp(lower.color.A, upper.color.A, t));

		// Clamp RGB values to valid range
		return Color.FromLinear(
			Math.Max(0.0, Math.Min(interpolated.R, 1.0)),
			Math.Max(0.0, Math.Min(interpolated.G, 1.0)),
			Math.Max(0.0, Math.Min(interpolated.B, 1.0)),
			interpolated.A
		);
	}

	private static double Lerp(double from, double to, double t) => from + ((to - from) * t);

	/// <summary>
	/// Holds the <see cref="ISemanticTheme.SemanticMapping"/> of a theme as it was read once, so the mapping
	/// methods don't rebuild it on every read.
	/// </summary>
	private sealed class ThemeSnapshot(Dictionary<SemanticMeaning, Collection<Color>> semanticMapping, bool isDarkTheme) : ISemanticTheme
	{
		public Dictionary<SemanticMeaning, Collection<Color>> SemanticMapping { get; } = semanticMapping;

		public bool IsDarkTheme { get; } = isDarkTheme;

		public static ISemanticTheme Of(ISemanticTheme theme) =>
			theme as ThemeSnapshot ?? new ThemeSnapshot(theme.SemanticMapping, theme.IsDarkTheme);
	}
}
