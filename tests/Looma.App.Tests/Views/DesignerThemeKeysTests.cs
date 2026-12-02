// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Text.RegularExpressions;
using Looma.Presentation.Themes;

namespace Looma.App.Tests.Views;

/// <summary>Toutes les couleurs du designer viennent de clés du thème : définies par défaut et surchargeables par un thème JSON.</summary>
public sealed partial class DesignerThemeKeysTests
{
    [Fact]
    public void Designer_colors_are_theme_keys()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Looma.sln"))) root = root.Parent!;
        var views = Path.Combine(root.FullName, "src", "Looma.Views");
        string Read(params string[] parts) => File.ReadAllText(Path.Combine([views, .. parts]));

        var configurable = typeof(ThemeOverrideDto).GetProperties()
            .Where(p => p.PropertyType.Namespace == typeof(ThemeOverrideDto).Namespace)
            .SelectMany(g => g.PropertyType.GetProperties().Select(p => p.Name)).ToHashSet();
        var defaults = KeyDefinition().Matches(Read("Styles", "Colors.axaml")).Select(m => m.Groups[1].Value).ToHashSet();

        var designerSources = Directory.GetFiles(Path.Combine(views, "UserControls", "Designer"))
            .Concat(Directory.GetFiles(Path.Combine(views, "Views", "Sections", "Patterns")));
        var used = designerSources.SelectMany(f => UsedKey().Matches(File.ReadAllText(f))).Select(m => m.Groups[1].Value)
            .Where(k => k.EndsWith("Brush") || k.StartsWith("SystemAccentColor")).ToHashSet();

        used.Should().Contain(["SheetPaperBrush", "AccentBrush"]);
        used.Should().BeSubsetOf(configurable, "chaque couleur doit être surchargeable par un thème");
        used.Should().BeSubsetOf(defaults, "chaque couleur doit avoir une valeur par défaut dans Colors.axaml");
        // seule couleur littérale tolérée : le repli d'une clé absente
        foreach (var f in Directory.GetFiles(Path.Combine(views, "UserControls", "Designer"), "*.cs"))
            Literal().Matches(File.ReadAllText(f)).Select(m => m.Value).Should().BeSubsetOf(["SKColors.Gray"], f);
    }

    [GeneratedRegex("x:Key=\"(\\w+)\"")]
    private static partial Regex KeyDefinition();

    [GeneratedRegex("(?:DynamicResource |StaticResource |C\\(\")(\\w+)")]
    private static partial Regex UsedKey();

    [GeneratedRegex("SKColors\\.\\w+|SKColor\\.Parse\\(\"#\\w+\"\\)|new SKColor\\(0x\\w+")]
    private static partial Regex Literal();
}
