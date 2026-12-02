// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia.Controls;
using Avalonia.Data;
using Looma.Presentation.Services;
using Looma.Views.Markup;

namespace Looma.App.Tests.Views;

public sealed class LocFormatExtensionTests
{
    [Fact]
    public void Formats_the_bound_value_with_the_translation_and_follows_language_changes()
    {
        var translation = TranslationService.Current;
        var previous = System.Globalization.CultureInfo.CurrentUICulture.Name;
        try
        {
            translation.SetCulture("fr");
            var text = new TextBlock { DataContext = new { Count = 3 } };
            var binding = (BindingBase)new LocFormatExtension("Patterns_Card_Projects") { Value = new Binding("Count") }.ProvideValue(null!);
            text.Bind(TextBlock.TextProperty, binding);

            text.Text.Should().Be("3 projet(s)");

            translation.SetCulture("en");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            text.Text.Should().Be("3 project(s)");
        }
        finally
        {
            translation.SetCulture(previous);
        }
    }
}
