// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.Concurrent;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using SkiaSharp;

namespace Looma.Views.UserControls.Designer;

/// <summary>
/// Couleurs d'un diagramme. <see cref="Default"/> = couleurs fixes (PDF) ; à l'écran, le contrôle les prend dans le thème.
/// <see cref="Alternate"/> = teintes alternées d'un rang à l'autre quand le rang n'a pas de couleur de fil.
/// </summary>
public sealed record ChartPalette(
    SKColor Accent, SKColor Alternate, SKColor Error, SKColor Muted, SKColor Guide, SKColor Text, SKColor OnAccent, SKColor Background)
{
    public static readonly ChartPalette Default = new(
        SKColor.Parse("#db2777"), SKColor.Parse("#7a6e72"), SKColor.Parse("#dc2626"), SKColor.Parse("#a89ba0"),
        SKColor.Parse("#f9a8d4"), SKColor.Parse("#4a4a4a"), SKColors.White, SKColors.White);
}

/// <summary>
/// Dessine un <see cref="ChartModel"/> sur un canvas Skia, en unités « maille » : l'appelant applique l'échelle
/// et la translation du viewBox. Partagé par l'écran (<see cref="PatternChart"/>) et l'export PDF.
/// </summary>
public static class ChartPainter
{
    private const float StrokeWidth = 0.08f;
    private const float Dim = 0.15f; // opacité des rangs hors focus

    private static readonly ConcurrentDictionary<string, SKPath?> Paths = new();

    private static SKPath? PathOf(string d) =>
        d.Length == 0 ? null : Paths.GetOrAdd(d, SKPath.ParseSvgPathData);

    /// <summary>Taille en unités « maille » à multiplier par l'échelle voulue.</summary>
    public static SKRect Bounds(ChartModel m) =>
        SKRect.Create((float)m.ViewBox.X, (float)m.ViewBox.Y, (float)m.ViewBox.Width, (float)m.ViewBox.Height);

    /// <summary>Dessine le diagramme ; <paramref name="focus"/> = rang mis en évidence (les autres passent à 15 %).</summary>
    public static void Paint(SKCanvas canvas, ChartModel m, PatternType technique, ChartPalette palette, int? focus = null)
    {
        float Op(int row) => focus is null || row == focus ? 1 : Dim;
        SKColor YarnHex(string? id) => YarnColors.All.FirstOrDefault(c => c.Id == id).Hex is { } hex ? SKColor.Parse(hex) : SKColor.Empty;
        SKColor ColorOf(int row, string? yarn, bool error) =>
            error ? palette.Error
            : YarnHex(yarn) is { Alpha: > 0 } y ? y
            : row == 0 ? palette.Muted
            : (row - 1) % 2 == 0 ? palette.Accent : palette.Alternate;

        using var stroke = new SKPaint();
        stroke.IsAntialias = true;
        stroke.Style = SKPaintStyle.Stroke;
        stroke.StrokeCap = SKStrokeCap.Round;
        stroke.StrokeJoin = SKStrokeJoin.Round;
        using var fill = new SKPaint();
        fill.IsAntialias = true;
        fill.Style = SKPaintStyle.Fill;

        void Stroke(SKColor c, float width, float opacity, SKPathEffect? effect = null)
        {
            stroke.Color = Fade(c, opacity);
            stroke.StrokeWidth = width;
            stroke.PathEffect = effect;
        }

        // guides des anneaux (arc de la part si non complet)
        foreach (var ring in m.Rings)
        {
            Stroke(palette.Guide, 0.05f, Op(ring.Row));
            var r = (float)ring.R;
            if (ring.Full || m.Sector is not { } s) canvas.DrawCircle(0, 0, r, stroke);
            else canvas.DrawArc(new SKRect(-r, -r, r, r), Deg(s.Start), Deg(s.End - s.Start), false, stroke);
        }
        using (var cutDash = SKPathEffect.CreateDash([0.25f, 0.15f], 0))
            foreach (var (a, b) in m.Cuts)
            {
                Stroke(palette.Muted, 0.05f, 1, cutDash);
                canvas.DrawLine(Pt(a), Pt(b), stroke);
            }
        if (m.Magic is { } magic)
        {
            using var dash = SKPathEffect.CreateDash([0.12f, 0.1f], 0);
            Stroke(palette.Muted, StrokeWidth, Op(0), dash);
            canvas.DrawCircle(Pt(magic), 0.3f, stroke);
        }
        stroke.PathEffect = null;

        foreach (var c in m.Cells)
        {
            var rect = SKRect.Create((float)c.X, (float)c.Y, 1, 1);
            var yarn = YarnHex(c.Color);
            fill.Color = Fade(c.Error ? SKColor.Parse("#fee2e2") : yarn.Alpha > 0 ? yarn.WithAlpha(115) : palette.Background, Op(c.Row));
            canvas.DrawRect(rect, fill);
            Stroke(palette.Guide, 0.04f, Op(c.Row));
            canvas.DrawRect(rect, stroke);
            if (ChartSymbols.Of(PatternType.Tricot, c.Abbr) is CellSymbol { Path: var d } && PathOf(d) is { } path)
                DrawPath(canvas, path, SKMatrix.CreateTranslation(rect.MidX, rect.MidY), false, Fade(palette.Text, Op(c.Row)), stroke, fill);
        }

        foreach (var p in m.Placed)
            if (ChartSymbols.Of(technique, p.Abbr) is { } def)
                DrawSymbol(canvas, def, p.B, p.T, p.At, p.Tan, Fade(ColorOf(p.Row, p.Color, p.Error), Op(p.Row)), stroke, fill);

        foreach (var l in m.Labels)
        {
            var at = new SKPoint((float)l.X, (float)l.Y);
            if (l.Kind == ChartLabelKind.Number)
            {
                // numéro de rang : pastille bien lisible ; le rang courant en plein
                var on = focus == l.Row;
                var opacity = focus is null || on ? 1 : 0.4f;
                fill.Color = Fade(on ? palette.Accent : palette.Background, opacity);
                canvas.DrawCircle(at, 0.42f, fill);
                Stroke(on ? palette.Accent : palette.Guide, 0.05f, opacity);
                canvas.DrawCircle(at, 0.42f, stroke);
                DrawText(canvas, l.Text, at, 0.5f, true, Fade(on ? palette.OnAccent : palette.Text, opacity), fill);
                continue;
            }
            var note = l.Kind == ChartLabelKind.Note;
            DrawText(canvas, note ? l.Text : $"⚠ {l.Text}", at, note ? 0.7f : 0.5f, note,
                Fade(note ? palette.Text : palette.Error, l.Row > 0 ? Op(l.Row) : 1), fill);
        }
    }

    /// <summary>
    /// Place un symbole : les tiges s'étirent de chaque base vers chaque sommet, les marques gardent leur taille.
    /// Public pour la légende (symbole seul sur une tige verticale).
    /// </summary>
    public static void DrawSymbol(SKCanvas canvas, SymbolDef def, IReadOnlyList<ChartPoint> b, IReadOnlyList<ChartPoint> t,
        ChartPoint at, ChartPoint tan, SKColor color, SKPaint stroke, SKPaint fill)
    {
        stroke.StrokeWidth = StrokeWidth;
        stroke.Color = color;
        switch (def)
        {
            case PointSymbol point when PathOf(point.Path) is { } path:
                DrawPath(canvas, path, Matrix(tan, new ChartPoint(-tan.Y, tan.X), at), point.Fill, color, stroke, fill);
                break;
            case StemSymbol stem when b.Count > 0 && t.Count > 0:
                var legs = t.Count > 1 ? t.Select(top => (B: b[0], T: top)) : b.Select(bottom => (B: bottom, T: t[0]));
                // sans tige (ms, mc…), le symbole ne penche pas : il reste perpendiculaire au rang
                var up = new ChartPoint(tan.Y, -tan.X);
                foreach (var (bb, tt) in legs)
                {
                    var len = Math.Sqrt((tt.X - bb.X) * (tt.X - bb.X) + (tt.Y - bb.Y) * (tt.Y - bb.Y));
                    var u = !stem.Stem || len < 1e-6 ? up : new ChartPoint((tt.X - bb.X) / len, (tt.Y - bb.Y) / len);
                    var n = new ChartPoint(-u.Y, u.X);
                    if (stem.Stem) canvas.DrawLine(Pt(bb), Pt(tt), stroke);
                    foreach (var mark in stem.Marks)
                    {
                        var o = new ChartPoint(tt.X + (bb.X - tt.X) * mark.T, tt.Y + (bb.Y - tt.Y) * mark.T);
                        if (PathOf(mark.Path) is { } path)
                            DrawPath(canvas, path, Matrix(n, new ChartPoint(-u.X, -u.Y), o), mark.Fill, color, stroke, fill);
                    }
                }
                break;
        }
    }

    private static void DrawPath(SKCanvas canvas, SKPath path, SKMatrix matrix, bool isFill, SKColor color, SKPaint stroke, SKPaint fill)
    {
        canvas.Save();
        canvas.Concat(in matrix);
        stroke.Color = color;
        fill.Color = color;
        canvas.DrawPath(path, isFill ? fill : stroke);
        canvas.Restore();
    }

    private static void DrawText(SKCanvas canvas, string text, SKPoint center, float size, bool bold, SKColor color, SKPaint paint)
    {
        var style = bold ? SKFontStyle.Bold : SKFontStyle.Normal;
        var typeface = SKTypeface.FromFamilyName(null, style);
        // ⚠ absent de la police par défaut sur certains systèmes : police de repli qui le contient
        foreach (var ch in text)
            if (ch > 0x2000 && !typeface.ContainsGlyph(ch) && SKFontManager.Default.MatchCharacter(null, style, null, ch) is { } fallback)
            {
                typeface = fallback;
                break;
            }
        using var font = new SKFont(typeface, size);
        font.Subpixel = true;
        font.LinearMetrics = true; // police de taille < 1 sous une échelle : sans ça, les avances sont arrondies ("1 1")
        font.Hinting = SKFontHinting.None;
        font.Edging = SKFontEdging.Antialias;
        paint.Color = color;
        var metrics = font.Metrics;
        canvas.DrawText(text, center.X, center.Y - (metrics.Ascent + metrics.Descent) / 2, SKTextAlign.Center, font, paint);
    }

    // matrix(a b c d e f) au sens SVG : axe x → (a, b), axe y → (c, d), origine (e, f)
    private static SKMatrix Matrix(ChartPoint x, ChartPoint y, ChartPoint o) =>
        new((float)x.X, (float)y.X, (float)o.X, (float)x.Y, (float)y.Y, (float)o.Y, 0, 0, 1);

    private static SKPoint Pt(ChartPoint p) => new((float)p.X, (float)p.Y);

    private static float Deg(double radians) => (float)(radians * 180 / Math.PI);

    private static SKColor Fade(SKColor c, float opacity) => c.WithAlpha((byte)Math.Round(c.Alpha * opacity));
}
