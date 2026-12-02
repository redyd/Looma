// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.Services;

namespace Looma.Views.UserControls.Designer;

/// <summary>Diagramme d'une partie avec zoom (30–600 %) ; <see cref="FocusRow"/> = rang mis en évidence.</summary>
public partial class PatternChartView : UserControl
{
    public const double MinZoom = 0.3;
    public const double MaxZoom = 6;

    public static readonly StyledProperty<ChartModel?> ModelProperty =
        PatternChart.ModelProperty.AddOwner<PatternChartView>();

    public static readonly StyledProperty<PatternType> TechniqueProperty =
        PatternChart.TechniqueProperty.AddOwner<PatternChartView>();

    public static readonly StyledProperty<int?> FocusRowProperty =
        PatternChart.FocusRowProperty.AddOwner<PatternChartView>();

    public PatternChartView()
    {
        InitializeComponent();
        // tunnel : avant que le ScrollViewer ne consomme la molette
        AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
        SetZoom(1);
    }

    public ChartModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public PatternType Technique
    {
        get => GetValue(TechniqueProperty);
        set => SetValue(TechniqueProperty, value);
    }

    public int? FocusRow
    {
        get => GetValue(FocusRowProperty);
        set => SetValue(FocusRowProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ModelProperty) Chart.Model = Model;
        else if (change.Property == TechniqueProperty) Chart.Technique = Technique;
        else if (change.Property == FocusRowProperty) Chart.FocusRow = FocusRow;
    }

    public static double Clamp(double zoom) => Math.Clamp(zoom, MinZoom, MaxZoom);

    private void SetZoom(double zoom)
    {
        Chart.Zoom = Clamp(zoom);
        ZoomLabel.Content = TranslationService.Current.Format("Designer_Chart_ZoomPercent", Math.Round(Chart.Zoom * 100));
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        SetZoom(Chart.Zoom * (e.Delta.Y > 0 ? 1.1 : 1 / 1.1));
        e.Handled = true;
    }

    private void OnZoomIn(object? sender, RoutedEventArgs e) => SetZoom(Chart.Zoom * 1.25);

    private void OnZoomOut(object? sender, RoutedEventArgs e) => SetZoom(Chart.Zoom / 1.25);

    private void OnZoomReset(object? sender, RoutedEventArgs e) => SetZoom(1);
}
