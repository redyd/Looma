// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Looma.Presentation.Services;

namespace Looma.Presentation.Validation;

/// <summary>Champ obligatoire : message affiché sous le champ, dans la langue de l'application.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredFieldAttribute : RequiredAttribute
{
    public override string FormatErrorMessage(string name) => TranslationService.Current["Validation_Required"];
}

/// <summary>Nombre strictement positif saisi en texte (culture courante).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PositiveNumberAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is string text && double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var number) && number > 0;

    public override string FormatErrorMessage(string name) => TranslationService.Current["Validation_PositiveNumber"];
}
