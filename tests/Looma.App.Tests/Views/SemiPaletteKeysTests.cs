// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Text.RegularExpressions;
using Looma.Presentation.Themes;

namespace Looma.App.Tests.Views;

/// <summary>Les jetons Semi/Ursa sont recolorés depuis des clés Looma existantes et surchargeables.</summary>
public sealed partial class SemiPaletteKeysTests
{
    [Fact]
    public void Semi_tokens_map_to_theme_keys()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Looma.sln"))) root = root.Parent!;
        var colors = File.ReadAllText(Path.Combine(root.FullName, "src", "Looma.Views", "Styles", "Colors.axaml"));
        var defaults = KeyDefinition().Matches(colors).Select(m => m.Groups[1].Value).ToHashSet();
        var configurable = typeof(ThemeOverrideDto).GetProperties()
            .Where(p => p.PropertyType.Namespace == typeof(ThemeOverrideDto).Namespace)
            .SelectMany(g => g.PropertyType.GetProperties().Select(p => p.Name)).ToHashSet();

        SemiPalette.Map.Keys.Should().Contain("SemiColorPrimary").And.NotContain(defaults, "on recolore la librairie, pas nos propres clés");
        SemiPalette.Map.Values.Should().BeSubsetOf(defaults).And.BeSubsetOf(configurable);
    }

    [GeneratedRegex("x:Key=\"(\\w+)\"")]
    private static partial Regex KeyDefinition();
}
