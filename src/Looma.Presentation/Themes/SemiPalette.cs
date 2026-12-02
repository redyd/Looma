// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace Looma.Presentation.Themes;

/// <summary>
/// Branche les jetons de couleur de Semi.Avalonia / Ursa sur les clés du thème Looma.
/// Semi référence ses jetons par alias statiques : on modifie donc la couleur des brushes Semi en place
/// (variantes Light et Dark), ce qui suffit à recolorer tous les contrôles de la librairie.
/// </summary>
public static class SemiPalette
{
    /// <summary>Jeton Semi → clé Looma (définie dans Colors.axaml et surchargeable par un thème JSON).</summary>
    public static readonly IReadOnlyDictionary<string, string> Map = new Dictionary<string, string>
    {
        ["SemiColorPrimary"] = "SubmitButtonBackgroundBrush",
        ["SemiColorPrimaryPointerover"] = "SubmitButtonHoverBackgroundBrush",
        ["SemiColorPrimaryActive"] = "SubmitButtonHoverBackgroundBrush",
        ["SemiColorPrimaryDisabled"] = "SubmitButtonDisabledBackgroundBrush",
        ["SemiColorPrimaryLight"] = "PrimaryLightBrush",
        ["SemiColorPrimaryLightPointerover"] = "BackgroundHoverBrush",
        ["SemiColorPrimaryLightActive"] = "PrimaryLightBrush",
        ["SemiColorFocusBorder"] = "FormControlFocusBorderBrush",
        ["SemiColorSecondary"] = "PrimaryDarkBrush",
        ["SemiColorSecondaryPointerover"] = "TabHoverForegroundBrush",
        ["SemiColorSecondaryActive"] = "TabHoverForegroundBrush",
        ["SemiColorSecondaryLight"] = "PrimaryLightBrush",
        ["SemiColorSecondaryLightPointerover"] = "BackgroundHoverBrush",
        ["SemiColorTertiary"] = "TextSecondaryBrush",
        ["SemiColorTertiaryPointerover"] = "TextPrimaryBrush",
        ["SemiColorTertiaryActive"] = "TextPrimaryBrush",
        ["SemiColorTertiaryLight"] = "BackgroundHoverBrush",
        ["SemiColorTertiaryLightPointerover"] = "BackgroundHoverBrush",
        ["SemiColorDanger"] = "DangerSolidButtonBackgroundBrush",
        ["SemiColorDangerPointerover"] = "DangerSolidButtonHoverBackgroundBrush",
        ["SemiColorDangerActive"] = "DangerSolidButtonHoverBackgroundBrush",
        ["SemiColorDangerLight"] = "DangerButtonBackgroundBrush",
        ["SemiColorDangerLightPointerover"] = "DangerButtonHoverBackgroundBrush",
        ["SemiColorDangerLightActive"] = "DangerButtonHoverBackgroundBrush",
        ["SemiColorSuccess"] = "NotificationSuccessAccentBrush",
        ["SemiColorSuccessLight"] = "NotificationSuccessBackgroundBrush",
        ["SemiColorWarning"] = "NotificationWarningAccentBrush",
        ["SemiColorWarningLight"] = "NotificationWarningBackgroundBrush",
        ["SemiColorInformation"] = "NotificationInfoAccentBrush",
        ["SemiColorInformationLight"] = "NotificationInfoBackgroundBrush",
        ["SemiColorLink"] = "DetailLinkForegroundBrush",
        ["SemiColorLinkPointerover"] = "TabHoverForegroundBrush",
        ["SemiColorLinkActive"] = "TabHoverForegroundBrush",
        ["SemiColorWindow"] = "BackgroundBrush",
        ["SemiColorBackground0"] = "BackgroundCardBrush",
        ["SemiColorBackground1"] = "BackgroundCardBrush",
        ["SemiColorBackground2"] = "BackgroundCardBrush",
        ["SemiColorBackground3"] = "BackgroundCardBrush",
        ["SemiColorBackground4"] = "BackgroundCardBrush",
        ["SemiColorNavBackground"] = "BackgroundCardBrush",
        ["SemiColorFill0"] = "FormControlBackgroundBrush",
        ["SemiColorFill1"] = "BackgroundHoverBrush",
        ["SemiColorFill2"] = "PrimaryLightBrush",
        ["SemiColorBorder"] = "FormControlBorderBrush",
        ["SemiColorText0"] = "TextPrimaryBrush",
        ["SemiColorText1"] = "TextPrimaryBrush",
        ["SemiColorText2"] = "TextSecondaryBrush",
        ["SemiColorText3"] = "FormControlPlaceholderForegroundBrush",
        ["SemiColorDisabledText"] = "FormControlPlaceholderForegroundBrush",
        ["SemiColorDisabledFill"] = "BackgroundHoverBrush",
        ["SemiColorDisabledBorder"] = "FormControlBorderBrush",
        ["SemiColorDisabledBackground"] = "BackgroundBrush",
        // Jetons de contrôle Ursa qui ne dérivent pas d'un SemiColor* : champs date bordés comme les autres
        ["CalendarDatePickerBorderBrush"] = "FormControlBorderBrush",
        ["CalendarDatePickerFocusBorderBrush"] = "FormControlFocusBorderBrush",
    };

    public static void Apply(Application app)
    {
        foreach (var (semiKey, loomaKey) in Map)
        {
            if (!app.TryGetResource(loomaKey, null, out var source) || source is not ISolidColorBrush { Color: var color })
                continue;

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                if (app.TryGetResource(semiKey, variant, out var target) && target is SolidColorBrush brush)
                    brush.Color = color;
            }
        }
    }
}
