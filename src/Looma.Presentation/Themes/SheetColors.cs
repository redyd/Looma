// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.


namespace Looma.Presentation.Themes;

/// <summary>Fiche patron (aperçu A4 et PDF) : du papier, d'où des couleurs propres, indépendantes du fond de l'application.</summary>
public class SheetColors
{
    public string? SheetPaperBrush { get; set; }
    public string? SheetPageEdgeBrush { get; set; }
    public string? SheetTextBrush { get; set; }
    public string? SheetMutedTextBrush { get; set; }
    public string? SheetAccentBrush { get; set; }
    public string? SheetFaintBrush { get; set; }
    public string? SheetErrorBrush { get; set; }
    public string? SheetErrorFillBrush { get; set; }
    public string? SheetRuleBrush { get; set; }
    public string? SheetGuideBrush { get; set; }
}
