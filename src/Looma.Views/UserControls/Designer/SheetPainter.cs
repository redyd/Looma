// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.Concurrent;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Shared.Designer;
using SkiaSharp;

namespace Looma.Views.UserControls.Designer;

/// <summary>
/// Met en page une <see cref="SheetDocument"/> sur des pages A4 (points PDF, marges 15 mm).
/// Une seule mise en page pour l'aperçu à l'écran et l'export PDF : ce qu'on voit est ce qui s'imprime.
/// La fiche est du papier : couleurs des clés <c>Sheet*</c> du thème (<see cref="SheetPalette"/>).
/// </summary>
public static class SheetPainter
{
    public const float PageWidth = 595.28f;
    public const float PageHeight = 841.89f;
    private const float Margin = 42.52f; // 15 mm
    private const float ContentWidth = PageWidth - 2 * Margin;
    private const float Bottom = PageHeight - Margin;
    private const float BodySize = 9.5f;
    private const float SmallSize = 8f;
    private const float LineFactor = 1.4f;
    private const float MaxChartUnit = 14; // points par maille au plus


    /// <summary>Pages de la fiche, chacune enregistrée comme une image vectorielle (à disposer par l'appelant).</summary>
    public static IReadOnlyList<SKPicture> Paginate(SheetDocument doc, SheetPalette palette)
    {
        var pages = new List<SKPicture>();
        using var recorder = new SKPictureRecorder();
        SKCanvas canvas = null!;
        var y = 0f;

        void NewPage()
        {
            if (canvas is not null) EndPage();
            canvas = recorder.BeginRecording(SKRect.Create(PageWidth, PageHeight));
            y = Margin;
        }

        // garde un bloc de hauteur h sur la page courante (nouvelle page s'il ne tient pas et que la page n'est pas vide)
        void Reserve(float h)
        {
            if (y + h > Bottom && y > Margin) NewPage();
        }

        NewPage();
        var chartUnit = ChartUnit(doc.Blocks.OfType<SheetChart>());
        using var paint = new SKPaint();
        paint.IsAntialias = true;

        foreach (var block in doc.Blocks)
        {
            switch (block)
            {
                case SheetTitle t:
                    DrawLine(canvas, palette, [new SheetRun(t.Kicker, Tone: SheetTone.Accent)], Margin, ref y, SmallSize, paint);
                    DrawLine(canvas, palette, [new SheetRun(t.Title, Bold: true, Tone: SheetTone.Accent)], Margin, ref y, 22, paint);
                    y += 4;
                    paint.Color = palette.Rule;
                    canvas.DrawRect(Margin, y, ContentWidth, 1.5f, paint);
                    y += 14;
                    break;

                case SheetHeading h:
                    Reserve(BodySize * LineFactor * 4); // pas de titre seul en bas de page
                    y += 8;
                    DrawLine(canvas, palette, [new SheetRun(h.Text, Bold: true, Tone: SheetTone.Accent)], Margin, ref y, 13, paint);
                    paint.Color = palette.Rule;
                    canvas.DrawRect(Margin, y + 1, ContentWidth, 0.8f, paint);
                    y += 7;
                    break;

                case SheetParagraph p:
                    var size = p.Small ? SmallSize : BodySize;
                    foreach (var line in Wrap(p.Runs, size, ContentWidth - (float)p.Indent))
                    {
                        Reserve(size * LineFactor);
                        DrawLine(canvas, palette, line, Margin + (float)p.Indent, ref y, size, paint);
                    }
                    y += 2;
                    break;

                case SheetLegend l:
                    const float cell = 28;
                    var half = ContentWidth / 2;
                    for (var i = 0; i < l.Stitches.Count; i += 2)
                    {
                        Reserve(cell);
                        var height = cell;
                        for (var j = i; j < Math.Min(i + 2, l.Stitches.Count); j++)
                        {
                            var x = Margin + (j - i) * half;
                            DrawSymbolIcon(canvas, palette, l.Technique, l.Stitches[j], new SKRect(x, y, x + 16, y + cell), paint);
                            var lines = Wrap([new SheetRun($"{l.Stitches[j].Abbr} : ", Bold: true), new SheetRun(l.Stitches[j].Name)], BodySize, half - 26);
                            var ly = y + Math.Max(0, (cell - lines.Count * BodySize * LineFactor) / 2);
                            foreach (var line in lines) DrawLine(canvas, palette, line, x + 20, ref ly, BodySize, paint);
                            height = Math.Max(height, ly - y);
                        }
                        y += height;
                    }
                    y += 4;
                    break;

                case SheetImages { Cover: true } img when Load(img.Paths[0]) is { } bitmap:
                    var scale = Math.Min(ContentWidth / bitmap.Width, 260f / bitmap.Height);
                    var (w, ht) = (bitmap.Width * scale, bitmap.Height * scale);
                    Reserve(ht);
                    canvas.DrawImage(bitmap, SKRect.Create(Margin + (ContentWidth - w) / 2, y, w, ht), Sampling);
                    y += ht + 12;
                    break;

                case SheetImages { Cover: false } img:
                    // 3 par ligne, photos entières (pas de recadrage) : chaque photo tient dans sa colonne,
                    // hauteur bornée pour les portraits ; la ligne prend la hauteur de sa plus grande photo
                    const float gap = 6;
                    var side = (ContentWidth - 2 * gap) / 3;
                    var images = img.Paths.Select(Load).OfType<SKImage>().ToList();
                    foreach (var row in images.Chunk(3))
                    {
                        var sizes = row.Select(im => Math.Min(side / im.Width, side * 1.4f / im.Height))
                            .Select((k, i) => new SKSize(row[i].Width * k, row[i].Height * k)).ToList();
                        var rowH = sizes.Max(sz => sz.Height);
                        Reserve(rowH);
                        for (var i = 0; i < row.Length; i++)
                            canvas.DrawImage(row[i], SKRect.Create(Margin + i * (side + gap) + (side - sizes[i].Width) / 2,
                                y + (rowH - sizes[i].Height) / 2, sizes[i].Width, sizes[i].Height), Sampling);
                        y += rowH + gap;
                    }
                    if (images.Count > 0) y += 12 - gap;
                    break;

                case SheetChart c:
                    var box = ChartPainter.Bounds(c.Model);
                    var chartH = box.Height * chartUnit;
                    Reserve(chartH + 40);
                    var titleY = y;
                    DrawLine(canvas, palette, [new SheetRun(c.Name, Bold: true, Tone: SheetTone.Accent)], Margin, ref y, 11, paint);
                    if (c.Dimensions is { } dims)
                    {
                        var dy = titleY;
                        var width = Measure(new SheetRun(dims, Tone: SheetTone.Muted), SmallSize);
                        DrawLine(canvas, palette, [new SheetRun(dims, Tone: SheetTone.Muted)], Margin + ContentWidth - width, ref dy, SmallSize, paint);
                    }
                    y += 4;
                    canvas.Save();
                    canvas.Translate(Margin + (ContentWidth - box.Width * chartUnit) / 2, y);
                    canvas.Scale(chartUnit);
                    canvas.Translate(-box.Left, -box.Top);
                    ChartPainter.Paint(canvas, c.Model, c.Technique, palette.Chart);
                    canvas.Restore();
                    y += chartH + 4;
                    if (c.Note is { } note)
                        foreach (var line in Wrap([new SheetRun(note, Tone: SheetTone.Muted)], SmallSize, ContentWidth))
                        {
                            var lw = line.Sum(r => Measure(r, SmallSize));
                            DrawLine(canvas, palette, line, Margin + (ContentWidth - lw) / 2, ref y, SmallSize, paint);
                        }
                    y += 14;
                    break;
            }
        }
        EndPage();
        return pages;

        // filigrane discret centré dans la marge du bas, puis page close
        void EndPage()
        {
            if (doc.Watermark is { Length: > 0 } mark)
            {
                var run = new SheetRun(mark, Tone: SheetTone.Muted);
                var footY = Bottom + 16;
                using var p = new SKPaint();
                p.IsAntialias = true;
                DrawLine(canvas, palette, [run], (PageWidth - Measure(run, 7)) / 2, ref footY, 7, p);
            }
            pages.Add(recorder.EndRecording());
        }
    }

    /// <summary>Écrit la fiche en PDF vectoriel.</summary>
    public static void WritePdf(SheetDocument doc, Stream stream, SheetPalette palette)
    {
        var pages = Paginate(doc, palette);
        try
        {
            using var pdf = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = doc.Title, Creator = "Looma" });
            foreach (var page in pages)
            {
                var canvas = pdf.BeginPage(PageWidth, PageHeight);
                canvas.DrawPicture(page);
                pdf.EndPage();
            }
            pdf.Close();
        }
        finally
        {
            foreach (var page in pages) page.Dispose();
        }
    }

    // même échelle pour tous les schémas : la plus grande qui fait tenir chacun dans la largeur et sur une page
    private static float ChartUnit(IEnumerable<SheetChart> charts) =>
        charts.Select(c => ChartPainter.Bounds(c.Model))
            .Aggregate(MaxChartUnit, (unit, b) => Math.Min(unit, Math.Min(ContentWidth / b.Width, (Bottom - Margin - 60) / b.Height)));

    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    // ---------- texte ----------

    private static SKColor ColorOf(SheetPalette palette, SheetTone tone) => tone switch
    {
        SheetTone.Muted => palette.Chart.Alternate,
        SheetTone.Error => palette.Chart.Error,
        SheetTone.Accent => palette.Chart.Accent,
        _ => palette.Chart.Text
    };

    private static readonly ConcurrentDictionary<(bool, bool, int), SKTypeface> Typefaces = new();

    private static SKFont FontOf(SheetRun run, float size)
    {
        // caractères absents de la police par défaut (⚠, ↳…) : police de repli qui les contient
        var style = new SKFontStyle(run.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal,
            run.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        var missing = run.Text.FirstOrDefault(ch => ch > 0x2000 && !Typefaces.GetOrAdd((run.Bold, run.Italic, 0), _ => SKTypeface.FromFamilyName(null, style)).ContainsGlyph(ch));
        var typeface = Typefaces.GetOrAdd((run.Bold, run.Italic, missing), _ =>
            missing == 0 ? SKTypeface.FromFamilyName(null, style) : SKFontManager.Default.MatchCharacter(null, style, null, missing) ?? SKTypeface.FromFamilyName(null, style));
        return new SKFont(typeface, size) { Subpixel = true, LinearMetrics = true, Edging = SKFontEdging.Antialias };
    }

    private const float DotWidth = 9;

    private static float Measure(SheetRun run, float size)
    {
        using var font = FontOf(run, size);
        return font.MeasureText(run.Text) + (run.Dot is null ? 0 : DotWidth);
    }

    /// <summary>Coupe les morceaux en lignes de largeur <paramref name="width"/> (aux espaces, sinon au caractère).</summary>
    private static List<List<SheetRun>> Wrap(IReadOnlyList<SheetRun> runs, float size, float width)
    {
        var lines = new List<List<SheetRun>> { new() };
        var x = 0f;
        foreach (var run in runs)
        {
            var paragraphs = run.Text.Replace("\r", "").Split('\n');
            for (var pi = 0; pi < paragraphs.Length; pi++)
            {
                if (pi > 0) { lines.Add([]); x = 0; }
                var dot = run.Dot;
                foreach (var word in SplitWords(paragraphs[pi]))
                {
                    var piece = run with { Text = word, Dot = dot };
                    var w = Measure(piece, size);
                    if (x + w > width && x > 0 && !string.IsNullOrWhiteSpace(word))
                    {
                        lines.Add([]);
                        x = 0;
                    }
                    if (x == 0 && string.IsNullOrWhiteSpace(word) && lines[^1].Count > 0) continue;
                    while (w > width && piece.Text.Length > 1) // mot plus long que la ligne
                    {
                        using var font = FontOf(piece, size);
                        var n = Math.Max(1, (int)font.BreakText(piece.Text, width - x - (piece.Dot is null ? 0 : DotWidth)));
                        lines[^1].Add(piece with { Text = piece.Text[..n] });
                        lines.Add([]);
                        x = 0;
                        piece = piece with { Text = piece.Text[n..], Dot = null };
                        w = Measure(piece, size);
                    }
                    lines[^1].Add(piece);
                    x += w;
                    dot = null;
                }
            }
        }
        return lines;
    }

    private static IEnumerable<string> SplitWords(string text)
    {
        var start = 0;
        for (var i = 1; i <= text.Length; i++)
            if (i == text.Length || (text[i] == ' ') != (text[i - 1] == ' '))
            {
                yield return text[start..i];
                start = i;
            }
    }

    private static void DrawLine(SKCanvas canvas, SheetPalette palette, IReadOnlyList<SheetRun> runs, float x, ref float y, float size, SKPaint paint)
    {
        var baseline = y + size;
        foreach (var run in runs)
        {
            if (run.Dot is { } hex)
            {
                paint.Color = SKColor.Parse(hex);
                canvas.DrawCircle(x + 3.5f, baseline - size * 0.35f, 3, paint);
                x += DotWidth;
            }
            using var font = FontOf(run, size);
            paint.Color = ColorOf(palette, run.Tone);
            canvas.DrawText(run.Text, x, baseline, SKTextAlign.Left, font, paint);
            x += font.MeasureText(run.Text);
        }
        y += size * LineFactor;
    }

    // ---------- légende ----------

    /// <summary>Le symbole seul : case tricot, ou tige verticale (port de SymbolIcon du prototype).</summary>
    private static void DrawSymbolIcon(SKCanvas canvas, SheetPalette palette, PatternType tech, StitchDef stitch, SKRect box, SKPaint paint)
    {
        if (ChartSymbols.Of(tech, stitch.Abbr) is not { } def) return;
        canvas.Save();
        using var stroke = new SKPaint();
        stroke.IsAntialias = true;
        stroke.Style = SKPaintStyle.Stroke;
        stroke.StrokeCap = SKStrokeCap.Round;
        stroke.StrokeJoin = SKStrokeJoin.Round;
        if (def is CellSymbol cellDef)
        {
            var s = box.Width;
            canvas.Translate(box.MidX, box.MidY);
            canvas.Scale(s);
            paint.Color = palette.Paper;
            canvas.DrawRect(-0.5f, -0.5f, 1, 1, paint);
            stroke.StrokeWidth = 0.05f;
            stroke.Color = palette.Chart.Guide;
            canvas.DrawRect(-0.5f, -0.5f, 1, 1, stroke);
            if (cellDef.Path.Length > 0)
            {
                using var path = SKPath.ParseSvgPathData(cellDef.Path);
                stroke.StrokeWidth = 0.08f;
                stroke.Color = palette.Chart.Text;
                canvas.DrawPath(path, cellDef.Fill ? paint : stroke);
            }
        }
        else
        {
            // tige verticale à l'échelle de la case, centrée entre sa base et son sommet
            var h = Math.Min(3.5, Math.Max(0.9, stitch.H == 0 ? 1 : stitch.H));
            var s = (float)Math.Min(10, (box.Height - 4) / (h + 0.6));
            const double baseY = 1.9;
            canvas.Translate(box.MidX, box.MidY);
            canvas.Scale(s);
            canvas.Translate(0, (float)-(baseY - h / 2));
            static List<ChartPoint> Legs(int n, double y) =>
                Enumerable.Range(0, Math.Max(1, n)).Select(k => new ChartPoint(n > 1 ? -0.5 + (double)k / (n - 1) : 0, y)).ToList();
            ChartPainter.DrawSymbol(canvas, def, Legs(stitch.Consumes, baseY), Legs(stitch.Produces, baseY - h),
                new ChartPoint(0, 1.5), new ChartPoint(1, 0), palette.Chart.Accent, stroke, paint);
        }
        canvas.Restore();
    }

    // ---------- photos ----------

    // ponytail: cache sans limite, à borner si les patrons ont des dizaines de photos
    private static readonly ConcurrentDictionary<string, SKImage?> Images = new();

    /// <summary>Photo réduite à 1600 px au plus, orientée selon l'EXIF ; null si illisible.</summary>
    private static SKImage? Load(string path) => Images.GetOrAdd(path, static p =>
    {
        try
        {
            using var codec = SKCodec.Create(p);
            if (codec is null) return null;
            using var raw = SKBitmap.Decode(codec);
            if (raw is null) return null;
            var scale = Math.Min(1f, 1600f / Math.Max(raw.Width, raw.Height));
            var turned = codec.EncodedOrigin is SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftBottom;
            int w = (int)(raw.Width * scale), h = (int)(raw.Height * scale);
            using var surface = SKSurface.Create(new SKImageInfo(turned ? h : w, turned ? w : h));
            var c = surface.Canvas;
            c.Translate(surface.Canvas.DeviceClipBounds.Width / 2f, surface.Canvas.DeviceClipBounds.Height / 2f);
            c.RotateDegrees(codec.EncodedOrigin switch
            {
                SKEncodedOrigin.RightTop => 90,
                SKEncodedOrigin.BottomRight => 180,
                SKEncodedOrigin.LeftBottom => 270,
                _ => 0
            });
            using var source = SKImage.FromBitmap(raw);
            c.DrawImage(source, SKRect.Create(-w / 2f, -h / 2f, w, h), Sampling);
            return surface.Snapshot();
        }
        catch (Exception)
        {
            return null; // fichier manquant ou format non pris en charge : la photo est ignorée
        }
    });
}
