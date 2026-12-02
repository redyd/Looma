// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Shared.Designer;
using Looma.Views.UserControls.Designer;
using SkiaSharp;

namespace Looma.App.Tests.Views;

/// <summary>Fiche A4 : pagination et PDF (photos réelles, photo manquante ignorée).</summary>
public sealed class SheetPainterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("looma-sheet-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private string Photo(string name, int w, int h, SKColor color)
    {
        using var bitmap = new SKBitmap(w, h);
        bitmap.Erase(color);
        var path = Path.Combine(_dir, name);
        using var file = File.Create(path);
        bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
        return path;
    }

    private SheetDocument Bear(int extraRows = 0)
    {
        var cover = Guid.NewGuid();
        var other = Guid.NewGuid();
        var head = new DesignPart(Guid.NewGuid(), "Tête", Construction.Round, 0,
        [
            new DesignRow(Guid.NewGuid(), "6 ms", 1, "A"), new DesignRow(Guid.NewGuid(), "6 aug ms"),
            new DesignRow(Guid.NewGuid(), "(1 ms, aug ms) x6"), new DesignRow(Guid.NewGuid(), "(2 ms, aug ms) x6", 1, null, "Placer les yeux entre les rangs 8 et 9, espacés de 6 mailles."),
            new DesignRow(Guid.NewGuid(), "24 ms", 4, "E"), new DesignRow(Guid.NewGuid(), "(2 ms, dim ms) x6"),
            new DesignRow(Guid.NewGuid(), "(1 ms, dim ms) x6"), new DesignRow(Guid.NewGuid(), "6 dim ms"),
            .. Enumerable.Range(0, extraRows).Select(_ => new DesignRow(Guid.NewGuid(), "6 ms")),
            new DesignRow(Guid.NewGuid(), "blabla")
        ]);
        var design = new PatternDesign
        {
            Description = "Un ourson tout doux à offrir. " + string.Concat(Enumerable.Repeat("Texte long pour vérifier le retour à la ligne. ", 8)),
            Yarn = "Coton 8/4", Tool = "Crochet 3 mm", Gauge = new Gauge(20, 22),
            Parts = [head, new DesignPart(Guid.NewGuid(), "Bande", Construction.Flat, 6, [new DesignRow(Guid.NewGuid(), "6 ms", 3)])],
            ImageIds = [cover, Guid.NewGuid(), other]
        };
        return PatternSheetBuilder.Build("Ourson", PatternType.Crochet, design, new Dictionary<Guid, string>
        {
            [cover] = Photo("cover.png", 800, 500, SKColors.Pink),
            [other] = Photo("other.png", 300, 600, SKColors.LightBlue)
        });
    }

    [Fact]
    public void Pdf_is_written_with_every_page()
    {
        var doc = Bear(extraRows: 80);
        var pages = SheetPainter.Paginate(doc, DesignerPalettes.Sheet());
        pages.Count.Should().BeGreaterThan(1);

        using var stream = new MemoryStream();
        SheetPainter.WritePdf(doc, stream, DesignerPalettes.Sheet());
        var pdf = System.Text.Encoding.ASCII.GetString(stream.ToArray());
        pdf.Should().StartWith("%PDF");
        System.Text.RegularExpressions.Regex.Count(pdf, @"/Type\s*/Page\b").Should().Be(pages.Count);

        if (Environment.GetEnvironmentVariable("LOOMA_CHART_DUMP") is { Length: > 0 } dir)
            for (var i = 0; i < pages.Count; i++)
            {
                using var bitmap = new SKBitmap((int)SheetPainter.PageWidth * 2, (int)SheetPainter.PageHeight * 2);
                using (var canvas = new SKCanvas(bitmap))
                {
                    canvas.Clear(SKColors.White);
                    canvas.Scale(2);
                    canvas.DrawPicture(pages[i]);
                }
                using var file = File.Create(Path.Combine(dir, $"sheet-{i + 1}.png"));
                bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
            }
        foreach (var page in pages) page.Dispose();
    }
}
