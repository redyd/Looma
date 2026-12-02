// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Globalization;
using Avalonia.Data.Converters;

namespace Looma.Views.Converters;

/// <summary>DateTimeOffset? (ViewModels) ⇄ DateTime? (sélecteur de date Ursa). Seule la date compte.</summary>
public class DateOffsetToDateConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DateTimeOffset date ? date.Date : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DateTime date ? new DateTimeOffset(date.Date) : null;
}
