// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Presentation.Services;
using Looma.Presentation.Themes;

namespace Looma.Presentation.Tests.Services;

public sealed class ThemeVariantTests
{
    [Theory]
    [InlineData("Dark", null, true)]
    [InlineData("light", "#ff0f172a", false)] // explicite : l'emporte sur le fond
    [InlineData(null, "#ff0f172a", true)]      // ancien thème sombre sans "Variant"
    [InlineData(null, "#FFF5F7", false)]
    [InlineData(null, null, false)]
    public void Variant_is_explicit_or_inferred_from_background(string? variant, string? background, bool dark)
    {
        var dto = new ThemeOverrideDto { Variant = variant, Background = new BackgroundColors { BackgroundBrush = background } };

        ThemeService.IsDark(dto).Should().Be(dark);
    }
}
