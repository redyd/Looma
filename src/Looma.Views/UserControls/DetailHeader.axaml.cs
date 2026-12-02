// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Looma.Views.UserControls;

public partial class DetailHeader : UserControl
{
    public static readonly StyledProperty<ICommand?> GoBackCommandProperty =
        AvaloniaProperty.Register<DetailHeader, ICommand?>(nameof(GoBackCommand));

    public static readonly StyledProperty<ICommand?> EditCommandProperty =
        AvaloniaProperty.Register<DetailHeader, ICommand?>(nameof(EditCommand));

    public static readonly StyledProperty<ICommand?> DeleteCommandProperty =
        AvaloniaProperty.Register<DetailHeader, ICommand?>(nameof(DeleteCommand));

    public static readonly StyledProperty<object?> TitleContentProperty =
        AvaloniaProperty.Register<DetailHeader, object?>(nameof(TitleContent));

    /// <summary>Boutons propres à la page, placés avant Modifier / Supprimer (masqués si leur commande est absente).</summary>
    public static readonly StyledProperty<object?> ActionsContentProperty =
        AvaloniaProperty.Register<DetailHeader, object?>(nameof(ActionsContent));

    public object? ActionsContent
    {
        get => GetValue(ActionsContentProperty);
        set => SetValue(ActionsContentProperty, value);
    }

    public ICommand? GoBackCommand
    {
        get => GetValue(GoBackCommandProperty);
        set => SetValue(GoBackCommandProperty, value);
    }

    public ICommand? EditCommand
    {
        get => GetValue(EditCommandProperty);
        set => SetValue(EditCommandProperty, value);
    }

    public ICommand? DeleteCommand
    {
        get => GetValue(DeleteCommandProperty);
        set => SetValue(DeleteCommandProperty, value);
    }

    public object? TitleContent
    {
        get => GetValue(TitleContentProperty);
        set => SetValue(TitleContentProperty, value);
    }

    public DetailHeader()
    {
        InitializeComponent();
    }

    private void OnDeleteClicked(object? sender, RoutedEventArgs e)
    {
        DeletePopup.IsOpen = true;
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        DeletePopup.IsOpen = false;
    }

    private void OnConfirmClicked(object? sender, RoutedEventArgs e)
    {
        DeletePopup.IsOpen = false;
        if (DeleteCommand?.CanExecute(null) == true)
            DeleteCommand.Execute(null);
    }
}