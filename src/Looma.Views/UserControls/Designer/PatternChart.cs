// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using SkiaSharp;

namespace Looma.Views.UserControls.Designer;

/// <summary>Surface de dessin d'un diagramme : taille = viewBox × <see cref="UnitSize"/> × <see cref="Zoom"/>.</summary>
public sealed class PatternChart : Control
{
    /// <summary>Pixels par maille à 100 %.</summary>
    public const double UnitSize = 22;

    public static readonly StyledProperty<ChartModel?> ModelProperty =
        AvaloniaProperty.Register<PatternChart, ChartModel?>(nameof(Model));

    public static readonly StyledProperty<PatternType> TechniqueProperty =
        AvaloniaProperty.Register<PatternChart, PatternType>(nameof(Technique));

    public static readonly StyledProperty<int?> FocusRowProperty =
        AvaloniaProperty.Register<PatternChart, int?>(nameof(FocusRow));

    public static readonly StyledProperty<double> ZoomProperty =
        AvaloniaProperty.Register<PatternChart, double>(nameof(Zoom), 1);

    static PatternChart()
    {
        AffectsMeasure<PatternChart>(ModelProperty, ZoomProperty);
        AffectsRender<PatternChart>(ModelProperty, TechniqueProperty, FocusRowProperty, ZoomProperty);
    }

    public PatternChart()
    {
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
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

    public double Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        Model is { } m ? new Size(m.ViewBox.Width * UnitSize * Zoom, m.ViewBox.Height * UnitSize * Zoom) : default;

    public override void Render(DrawingContext context)
    {
        if (Model is { } model)
            context.Custom(new DrawOperation(new Rect(Bounds.Size), model, Technique, FocusRow, UnitSize * Zoom, ThemePalette()));
    }

    // couleurs du thème ; les couleurs de fil restent celles du patron
    private ChartPalette ThemePalette()
    {
        var d = ChartPalette.Default;
        SKColor Brush(string key, SKColor fallback) =>
            this.TryFindResource(key, ActualThemeVariant, out var r) && r is ISolidColorBrush b ? b.Color.ToSKColor() : fallback;
        return new ChartPalette(
            Brush("AccentBrush", d.Accent), Brush("TextSecondaryBrush", d.Alternate), Brush("ErrorBrush", d.Error),
            Brush("FormHintForegroundBrush", d.Muted), Brush("BorderBrush", d.Guide), Brush("TextPrimaryBrush", d.Text),
            Brush("TextOnPrimaryBrush", d.OnAccent), Brush("BackgroundCardBrush", d.Background));
    }

    private sealed class DrawOperation(Rect bounds, ChartModel model, PatternType technique, int? focus, double scale, ChartPalette palette)
        : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public bool HitTest(Point p) => false;

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            canvas.Save();
            canvas.ClipRect(bounds.ToSKRect());
            canvas.Scale((float)scale);
            canvas.Translate((float)-model.ViewBox.X, (float)-model.ViewBox.Y);
            ChartPainter.Paint(canvas, model, technique, palette, focus);
            canvas.Restore();
        }
    }
}
