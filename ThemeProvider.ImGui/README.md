# ThemeProvider.ImGui

**Semantic theme mapping for Dear ImGui applications**

This library provides seamless integration between ThemeProvider's semantic color system and Dear ImGui, automatically generating complete ImGui color palettes from semantic themes.

## Features

- **🎨 Complete ImGui Coverage**: Maps all 50+ ImGui colors systematically
- **🧠 Semantic Intelligence**: Uses semantic requests (meaning and priority) rather than arbitrary color names
- **⚡ One-Line Integration**: Replace manual color mapping with a single method call
- **🎯 Smart Defaults**: Automatic fallbacks for unmapped colors
- **🔧 Interactive States**: Brightness adjustments for hover/active states
- **♿ Accessibility Aware**: Maintains proper contrast ratios

## Installation

Add a reference to the `ThemeProvider.ImGui` package:

```xml
<PackageReference Include="ktsu.ThemeProvider.ImGui" />
```

## Quick Start

```csharp
using System.Collections.Generic;
using System.Numerics;
using Hexa.NET.ImGui;
using ktsu.ThemeProvider;
using ktsu.ThemeProvider.ImGui;

// Create your semantic theme, by type or by name
ISemanticTheme theme = new ktsu.ThemeProvider.Themes.Catppuccin.Mocha();
// ISemanticTheme theme = ThemeRegistry.FindTheme("Catppuccin Mocha")!.CreateInstance();

// Create the mapper
ImGuiPaletteMapper imguiMapper = new();

// Get complete ImGui color palette
IReadOnlyDictionary<ImGuiCol, Vector4> imguiColors = imguiMapper.MapTheme(theme);

// Apply to ImGui (in your render loop)
ImGuiStylePtr style = ImGui.GetStyle();
foreach ((ImGuiCol colorKey, Vector4 colorValue) in imguiColors)
{
    style.Colors[(int)colorKey] = colorValue;
}
```

`MapTheme` needs at least one `Neutral`, `Primary` and `Alternate` color. A custom `ISemanticTheme` that leaves one out is refused with an `ArgumentException` naming the missing meanings. Every built-in theme defines all three.

## Semantic Mappings

Each ImGui color is drawn from a `SemanticMeaning` at a `Priority`. A few of the mappings:

| ImGui Element | Semantic Mapping |
|---------------|------------------|
| `ImGuiCol.Text` | Neutral / VeryHigh |
| `ImGuiCol.TextDisabled` | Neutral / High |
| `ImGuiCol.WindowBg` | Neutral / VeryLow |
| `ImGuiCol.FrameBg` | Neutral / Low |
| `ImGuiCol.Button` | Primary / VeryLow |
| `ImGuiCol.ButtonHovered` | Primary / Low |
| `ImGuiCol.CheckMark` | Primary / VeryHigh |
| `ImGuiCol.PlotHistogram` | Alternate / Medium |
| `ImGuiCol.TextSelectedBg` | Alternate / High |

Neutral colors spread across the theme's whole lightness range. Every other meaning uses 20-82% of it. In a dark theme a higher priority is lighter, and in a light theme it is darker. The full mapping is in [`ImGuiPaletteMapper.cs`](ImGuiPaletteMapper.cs).

## Advanced Usage

### Custom Framework Integration

```csharp
using System.Collections.Generic;
using ktsu.Semantics.Color;
using ktsu.ThemeProvider;

// Implement IPaletteMapper for other UI frameworks
public class MyFrameworkMapper : IPaletteMapper<MyFrameworkColor, MyColorType>
{
    public string FrameworkName => "My UI Framework";

    public IReadOnlyDictionary<MyFrameworkColor, MyColorType> MapTheme(ISemanticTheme theme)
    {
        IReadOnlyDictionary<SemanticColorRequest, Color> palette = SemanticColorMapper.MakeCompletePalette(theme);

        // Your mapping logic here, for example:
        // result[MyFrameworkColor.Text] = ToMyColor(palette[new(SemanticMeaning.Neutral, Priority.VeryHigh)]);
    }
}
```

## Benefits Over Manual Mapping

**Before** (Manual approach):
```csharp
// Tedious manual mapping of 50+ colors
colors[ImGuiCol.Text] = new Vector4(0.80f, 0.84f, 0.96f, 1.00f);
colors[ImGuiCol.Button] = new Vector4(0.19f, 0.20f, 0.27f, 1.00f);
colors[ImGuiCol.WindowBg] = new Vector4(0.12f, 0.12f, 0.18f, 1.00f);
// ... 50+ more lines
// Missing colors = broken UI
// Inconsistent semantic usage
```

**After** (Systematic approach):
```csharp
// One line for complete, consistent theming
var imguiColors = imguiMapper.MapTheme(theme);
// All colors mapped systematically
// Automatic fallbacks
// Semantic consistency guaranteed
```

## Examples

See the [ThemeProvider.Demo](../ThemeProvider.Demo/) project for a complete working example showcasing:

- Theme overview and color exploration
- Semantic color specification builder
- Live palette generation
- ImGui mapping demonstration
- Accessibility testing

## Contributing

This library is part of the broader ThemeProvider ecosystem. Contributions are welcome! Please follow the semantic color principles:

1. **Semantic First**: Colors should be defined by purpose, not appearance
2. **Systematic**: Mappings should follow consistent patterns
3. **Accessible**: Always consider contrast and readability
4. **Extensible**: Design for easy adaptation to other frameworks

## License

Licensed under the MIT License. See [LICENSE](../LICENSE.md) for details.
