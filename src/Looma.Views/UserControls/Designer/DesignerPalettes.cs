// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using SkiaSharp;

namespace Looma.Views.UserControls.Designer;

/// <summary>Fiche : couleurs du papier + celles de ses schémas.</summary>
public sealed record SheetPalette(SKColor Paper, SKColor Edge, SKColor Rule, ChartPalette Chart);

/// <summary>
/// Palettes résolues depuis les clés du thème (Colors.axaml, surchargeables par un thème JSON) :
/// aucune couleur en dur dans le designer, hors couleurs de fil choisies par l'utilisateur.
/// </summary>
public static class DesignerPalettes
{
    /// <summary>Diagramme à l'écran : couleurs de l'application.</summary>
    public static ChartPalette Screen(Control owner)
    {
        SKColor C(string key) => Resolve(owner.TryFindResource(key, owner.ActualThemeVariant, out var r) ? r : null);
        return new ChartPalette(C("AccentBrush"), C("TextSecondaryBrush"), C("ErrorBrush"), C("AlertErrorBackgroundBrush"),
            C("FormHintForegroundBrush"), C("BorderBrush"), C("TextPrimaryBrush"), C("TextOnPrimaryBrush"), C("BackgroundCardBrush"));
    }

    /// <summary>Fiche A4 (aperçu et PDF) : clés <c>Sheet*</c>, le papier ne suit pas le fond de l'application.</summary>
    public static SheetPalette Sheet()
    {
        SKColor C(string key) => Resolve(Application.Current?.TryGetResource(key, null, out var r) == true ? r : null);
        var paper = C("SheetPaperBrush");
        return new SheetPalette(paper, C("SheetPageEdgeBrush"), C("SheetRuleBrush"),
            new ChartPalette(C("SheetAccentBrush"), C("SheetMutedTextBrush"), C("SheetErrorBrush"), C("SheetErrorFillBrush"),
                C("SheetFaintBrush"), C("SheetGuideBrush"), C("SheetTextBrush"), paper, paper));
    }

    private static SKColor Resolve(object? resource) => resource switch
    {
        ISolidColorBrush b => new SKColor(b.Color.R, b.Color.G, b.Color.B, b.Color.A),
        Color c => new SKColor(c.R, c.G, c.B, c.A),
        _ => SKColors.Gray // clé absente : visible sans planter
    };
}
