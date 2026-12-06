// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Text.Json;
using Looma.Presentation.Services;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Looma.Presentation.Themes;

namespace Looma.Presentation.Services;

public class ThemeService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    /// <summary>
    /// Couleurs du thème choisi, dans un dictionnaire fusionné après Colors.axaml (le dernier fusionné gagne).
    /// Le remplacer d'un bloc ne notifie l'interface qu'une fois : écrire clé par clé la re-résolvait des centaines de fois (gel).
    /// </summary>
    private ResourceDictionary? _overrides;

    public void ApplyOverride(string jsonPath)
    {
        var dto = ReadTheme(jsonPath);
        if (dto is null) return;

        var resources = new ResourceDictionary();

        ApplyGroup(resources, dto.Accent);
        ApplyGroup(resources, dto.Primary);
        ApplyGroup(resources, dto.Text);
        ApplyGroup(resources, dto.Background);
        ApplyGroup(resources, dto.State);
        ApplyGroup(resources, dto.Borders);
        ApplyGroup(resources, dto.Buttons);
        ApplyGroup(resources, dto.Forms);
        ApplyGroup(resources, dto.Surfaces);
        ApplyGroup(resources, dto.Navigation);
        ApplyGroup(resources, dto.Ribbons);
        ApplyGroup(resources, dto.Elements);
        ApplyGroup(resources, dto.Notifications);
        ApplyGroup(resources, dto.Charts);
        ApplyGroup(resources, dto.Sheet);

        SetOverrides(resources);
        Application.Current!.RequestedThemeVariant = IsDark(dto) ? ThemeVariant.Dark : ThemeVariant.Light;
        SemiPalette.Apply(Application.Current);
    }

    /// <summary>Variante explicite, sinon déduite du fond (thèmes déjà installés avant l'ajout de "Variant").</summary>
    public static bool IsDark(ThemeOverrideDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.Variant))
            return string.Equals(dto.Variant, nameof(ThemeVariant.Dark), StringComparison.OrdinalIgnoreCase);

        return Color.TryParse(dto.Background?.BackgroundBrush, out var bg)
               && (0.2126 * bg.R + 0.7152 * bg.G + 0.0722 * bg.B) / 255 < 0.5;
    }

    public string? GetThemeName(string jsonPath)
    {
        var dto = ReadTheme(jsonPath);
        return string.IsNullOrWhiteSpace(dto?.Name)
            ? null
            : dto.Name;
    }

    public void ResetToDefault()
    {
        SetOverrides(null);
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        SemiPalette.Apply(Application.Current);
    }

    public void ExportCurrentOverride(string destinationPath)
    {
        var directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var dto = BuildCurrentOverride();
        var json = JsonSerializer.Serialize(dto, JsonOptions);
        File.WriteAllText(destinationPath, json);
    }

    private void SetOverrides(ResourceDictionary? overrides)
    {
        var merged = Application.Current!.Resources.MergedDictionaries;
        var index = _overrides is null ? -1 : merged.IndexOf(_overrides);
        if (overrides is null)
        {
            if (index >= 0) merged.RemoveAt(index);
        }
        else if (index >= 0) merged[index] = overrides;
        else merged.Add(overrides);
        _overrides = overrides;
    }

    private static void ApplyGroup(IResourceDictionary resources, object? group)
    {
        if (group is null) return;

        foreach (var prop in group.GetType().GetProperties())
        {
            var value = prop.GetValue(group) as string;
            if (value is null) continue;

            if (!Color.TryParse(value, out var color))
            {
                continue;
            }

            if (prop.Name.StartsWith("SystemAccentColor"))
            {
                resources[prop.Name] = color;
            }
            else
            {
                resources[prop.Name] = new SolidColorBrush(color);
            }
        }
    }

    private static ThemeOverrideDto? ReadTheme(string jsonPath)
    {
        try
        {
            var json = File.ReadAllText(jsonPath);
            return JsonSerializer.Deserialize<ThemeOverrideDto>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                BuildJsonErrorMessage(TranslationService.Current["Theme_FileLabel"], jsonPath, ex),
                ex);
        }
    }

    private static string BuildJsonErrorMessage(string label, string path, JsonException ex)
    {
        var fileName = Path.GetFileName(path);
        var location = ex.LineNumber is null || ex.BytePositionInLine is null
            ? string.Empty
            : TranslationService.Current.Format("Theme_JsonErrorLocation", ex.LineNumber + 1, ex.BytePositionInLine + 1);

        return TranslationService.Current.Format("Theme_InvalidJson", label, fileName, location);
    }

    private static ThemeOverrideDto BuildCurrentOverride()
    {
        var resources = Application.Current!.Resources;

        return new ThemeOverrideDto
        {
            Name = "Export Looma",
            Variant = Application.Current.ActualThemeVariant == ThemeVariant.Dark ? nameof(ThemeVariant.Dark) : null,
            Accent = BuildGroup<AccentColors>(resources),
            Primary = BuildGroup<PrimaryColors>(resources),
            Text = BuildGroup<TextColors>(resources),
            Background = BuildGroup<BackgroundColors>(resources),
            State = BuildGroup<StateColors>(resources),
            Borders = BuildGroup<BorderColors>(resources),
            Buttons = BuildGroup<ButtonColors>(resources),
            Forms = BuildGroup<FormColors>(resources),
            Surfaces = BuildGroup<SurfaceColors>(resources),
            Navigation = BuildGroup<NavigationColors>(resources),
            Ribbons = BuildGroup<RibbonColors>(resources),
            Elements = BuildGroup<ElementColors>(resources),
            Notifications = BuildGroup<NotificationColors>(resources),
            Charts = BuildGroup<ChartColors>(resources),
            Sheet = BuildGroup<SheetColors>(resources)
        };
    }

    private static T BuildGroup<T>(IResourceDictionary resources)
        where T : new()
    {
        var group = new T();

        foreach (var prop in typeof(T).GetProperties())
        {
            var key = prop.Name;
            var value = TryGetResourceValue(key, out var resourceValue)
                ? resourceValue
                : null;
            var color = value switch
            {
                Color c => c,
                ISolidColorBrush brush => brush.Color,
                _ => (Color?)null
            };

            if (color.HasValue)
            {
                prop.SetValue(group, color.Value.ToString());
            }
        }

        return group;
    }

    private static bool TryGetResourceValue(string key, out object? value)
    {
        value = null;

        if (Application.Current is null)
            return false;

        return Application.Current.TryGetResource(key, null, out value);
    }
}
