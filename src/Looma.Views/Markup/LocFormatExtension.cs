// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Looma.Presentation.Services;

namespace Looma.Views.Markup;

/// <summary>
/// Texte traduit avec une valeur : <c>{loc:LocFormat Patterns_Card_Documents, Value={Binding DocumentCount}}</c>.
/// Suit les changements de langue comme <see cref="LocExtension"/> (remplace les <c>StringFormat</c> en dur).
/// </summary>
public sealed class LocFormatExtension : MarkupExtension
{
    public LocFormatExtension()
    {
    }

    public LocFormatExtension(string key)
    {
        Key = key;
    }

    public string Key { get; set; } = string.Empty;

    public BindingBase? Value { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new MultiBinding
        {
            Bindings =
            [
                new Binding($"[{Key}]") { Source = TranslationService.Current, Mode = BindingMode.OneWay },
                Value ?? new Binding()
            ],
            Converter = Formatter
        };

    private static readonly IMultiValueConverter Formatter = new FuncMultiValueConverter<object?, string>(values =>
    {
        var list = values.ToList();
        return list is [string format, var value] ? string.Format(CultureInfo.CurrentCulture, format, value) : string.Empty;
    });
}
