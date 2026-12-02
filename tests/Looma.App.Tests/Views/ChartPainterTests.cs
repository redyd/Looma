// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Views.UserControls.Designer;
using SkiaSharp;

namespace Looma.App.Tests.Views;

/// <summary>Le painter dessine chaque mode de diagramme (écran et futur PDF) sans erreur.</summary>
public class ChartPainterTests
{
    private static DesignPart Part(Construction construction, int start, params (string Text, int Times, string? Color)[] rows) =>
        new(Guid.NewGuid(), "P", construction, start, rows.Select(r => new DesignRow(Guid.NewGuid(), r.Text, r.Times, r.Color)).ToList());

    public static TheoryData<string, PatternType, DesignPart> Charts() => new()
    {
        { "bear", PatternType.Crochet, Part(Construction.Round, 0, ("6 ms", 1, null), ("6 aug ms", 1, "A"), ("(1 ms, aug ms) x6", 1, null),
            ("(2 ms, aug ms) x6", 1, null), ("24 ms", 4, "E"), ("(2 ms, dim ms) x6", 1, null), ("(1 ms, dim ms) x6", 1, null), ("6 dim ms", 1, null)) },
        { "coaster", PatternType.Crochet, Part(Construction.Round, 0, ("12 br", 1, "B"), ("(1 mc, aug5 br) x6", 1, "A"),
            ("(1 ms, 5 ml, 5 saut) x6", 1, "C"), ("(1 ms, 2 saut, aug7 br, 2 saut) x6", 1, "C"), ("(3 ms, aug ms) x12", 1, "C"),
            ("(1 br, 1 ml, 1 saut) x30", 1, "D"), ("(2 ms, 1 picot) x30", 1, "A")) },
        { "flat", PatternType.Crochet, Part(Construction.Flat, 6, ("6 ms", 1, null), ("3 dim", 1, null), ("blabla", 1, null),
            ("3 aug", 1, null), ("(2 br, 1 dim br) x3", 1, null), ("msar, msav, brrav, brrar, écr, pop", 1, null)) },
        { "knit", PatternType.Tricot, Part(Construction.Flat, 10, ("(1 end, 1 env) xfin", 2, "A"), ("1 surjet, 6 end, 1 2ens", 1, null),
            ("1 end, 1 jeté, 1 3ens, 1 aug, 1 glis, 1 torse, 2 end", 1, null)) }
    };

    [Theory]
    [MemberData(nameof(Charts))]
    public void Paint_DrawsEveryMode(string name, PatternType tech, DesignPart part)
    {
        var model = ChartLayout.Build(part, tech)!;
        const float scale = 22;
        var b = ChartPainter.Bounds(model);
        using var bitmap = new SKBitmap((int)Math.Ceiling(b.Width * scale), (int)Math.Ceiling(b.Height * scale));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(scale);
            canvas.Translate(-b.Left, -b.Top);
            ChartPainter.Paint(canvas, model, tech, DesignerPalettes.Sheet().Chart, focus: name == "bear" ? 3 : null);
        }

        bitmap.Pixels.Count(p => p != SKColors.White).Should().BeGreaterThan(bitmap.Pixels.Length / 100);
        if (Environment.GetEnvironmentVariable("LOOMA_CHART_DUMP") is { Length: > 0 } dir)
        {
            using var file = File.Create(Path.Combine(dir, $"{name}.png"));
            bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
        }
    }
}
