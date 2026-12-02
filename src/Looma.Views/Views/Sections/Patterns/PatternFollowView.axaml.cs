// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Looma.Presentation.ViewModels.Sections.Patterns;

namespace Looma.Views.Views.Sections.Patterns;

public partial class PatternFollowView : UserControl
{
    private PatternFollowViewModel? _vm;
    private TopLevel? _topLevel;

    public PatternFollowView()
    {
        InitializeComponent();
    }

    private PatternFollowViewModel? Vm => DataContext as PatternFollowViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null) _vm.PropertyChanged -= OnVmChanged;
        _vm = Vm;
        if (_vm is not null) _vm.PropertyChanged += OnVmChanged;
    }

    // ← → et Espace sur toute la fenêtre tant que l'écran est affiché (sauf pendant une saisie de texte)
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        Dispatcher.UIThread.Post(ScrollToCurrent, DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _topLevel?.RemoveHandler(KeyDownEvent, OnKeyDown);
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (Vm is not { } vm || e.Source is TextBox) return;
        switch (e.Key)
        {
            case Key.Right or Key.Space:
                vm.NextCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Left:
                vm.PreviousCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnRowTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as Control)?.DataContext is FollowRowViewModel row) row.SelectCommand.Execute(null);
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PatternFollowViewModel.CurrentRow))
            Dispatcher.UIThread.Post(ScrollToCurrent, DispatcherPriority.Loaded);
    }

    // la ligne courante reste visible : défilement automatique
    private void ScrollToCurrent()
    {
        if (Vm?.CurrentRow is not { } row) return;
        var index = Vm.Rows.ToList().IndexOf(row);
        if (index >= 0 && RowsList.ContainerFromIndex(index) is { } container) container.BringIntoView();
    }
}
