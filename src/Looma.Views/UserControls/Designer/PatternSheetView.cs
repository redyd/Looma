// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Looma.Presentation.ViewModels.Shared.Designer;
using SkiaSharp;

namespace Looma.Views.UserControls.Designer;

/// <summary>Aperçu de la fiche : les pages A4 du PDF, empilées et ajustées à la largeur disponible.</summary>
public sealed class PatternSheetView : Control
{
    private const double Gap = 16;

    public static readonly StyledProperty<SheetDocument?> DocumentProperty =
        AvaloniaProperty.Register<PatternSheetView, SheetDocument?>(nameof(Document));

    private IReadOnlyList<SKPicture> _pages = [];
    private SheetPalette _palette = DesignerPalettes.Sheet();

    static PatternSheetView()
    {
        AffectsMeasure<PatternSheetView>(DocumentProperty);
    }

    public SheetDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DocumentProperty) Repaginate();
    }

    public PatternSheetView()
    {
        ResourcesChanged += (_, _) => Repaginate(); // thème JSON appliqué depuis les paramètres
    }

    private void Repaginate()
    {
        _palette = DesignerPalettes.Sheet();
        // les anciennes pages peuvent encore être dans une opération de dessin en cours : on laisse le GC les libérer
        _pages = Document is { } doc ? SheetPainter.Paginate(doc, _palette) : [];
        InvalidateMeasure();
        InvalidateVisual();
    }

    private double Scale(double width) => width / SheetPainter.PageWidth;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? SheetPainter.PageWidth : availableSize.Width;
        var pageH = SheetPainter.PageHeight * Scale(width);
        return new Size(width, _pages.Count == 0 ? 0 : _pages.Count * pageH + (_pages.Count - 1) * Gap);
    }

    public override void Render(DrawingContext context)
    {
        if (_pages.Count > 0) context.Custom(new DrawOperation(new Rect(Bounds.Size), _pages, Scale(Bounds.Width), _palette));
    }

    private sealed class DrawOperation(Rect bounds, IReadOnlyList<SKPicture> pages, double scale, SheetPalette palette) : ICustomDrawOperation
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
            using var paper = new SKPaint();
            paper.Color = palette.Paper;
            using var edge = new SKPaint();
            edge.Color = palette.Edge;
            edge.Style = SKPaintStyle.Stroke;
            canvas.Save();
            canvas.ClipRect(bounds.ToSKRect());
            canvas.Scale((float)scale);
            foreach (var page in pages)
            {
                var sheet = SKRect.Create(SheetPainter.PageWidth, SheetPainter.PageHeight);
                canvas.DrawRect(sheet, paper);
                canvas.DrawRect(sheet, edge);
                canvas.DrawPicture(page);
                canvas.Translate(0, SheetPainter.PageHeight + (float)(Gap / scale));
            }
            canvas.Restore();
        }
    }
}
