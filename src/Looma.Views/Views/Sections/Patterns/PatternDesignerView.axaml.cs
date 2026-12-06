// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Views.Views.Sections.Patterns;

public partial class PatternDesignerView : UserControl
{
    public PatternDesignerView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Clic sur une boîte (bloc, répétition ou rang) : la plus petite boîte cliquée devient le point d'insertion.
    /// L'événement remonte de la boîte intérieure vers les parentes : la première le traite et l'arrête.
    /// </summary>
    private void OnBoxTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Control box || ClickedAControl(e.Source as Visual, box)) return;
        switch (box.DataContext)
        {
            case BlockViewModel block:
                block.SelectCommand.Execute(null);
                break;
            case DesignRowViewModel { IsTextMode: false } row:
                row.Blocks.SelectRowCommand.Execute(null);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // un clic dans un champ ou un bouton du bloc garde son propre effet
    private static bool ClickedAControl(Visual? source, Control box)
    {
        for (var v = source; v is not null && v != box; v = v.GetVisualParent())
            if (v is InputElement { Focusable: true }) return true;
        return false;
    }
}
