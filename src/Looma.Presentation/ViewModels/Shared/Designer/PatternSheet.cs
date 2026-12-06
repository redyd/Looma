// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Globalization;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.Services;

namespace Looma.Presentation.ViewModels.Shared.Designer;

public enum SheetTone { Normal, Muted, Error, Accent }

/// <summary>Morceau de texte d'un paragraphe ; <see cref="Dot"/> = pastille de couleur (hex) dessinée avant le texte.</summary>
public sealed record SheetRun(string Text, bool Bold = false, bool Italic = false, SheetTone Tone = SheetTone.Normal, string? Dot = null);

public abstract record SheetBlock;

public sealed record SheetTitle(string Kicker, string Title) : SheetBlock;

public sealed record SheetHeading(string Text) : SheetBlock;

public sealed record SheetParagraph(IReadOnlyList<SheetRun> Runs, bool Small = false, double Indent = 0) : SheetBlock;

public sealed record SheetLegend(PatternType Technique, IReadOnlyList<StitchDef> Stitches) : SheetBlock;

/// <summary>Photos : <see cref="Cover"/> = une seule grande photo, sinon grille de 3 colonnes.</summary>
public sealed record SheetImages(IReadOnlyList<string> Paths, bool Cover = false) : SheetBlock;

public sealed record SheetChart(string Name, string? Dimensions, string? Note, ChartModel Model, PatternType Technique) : SheetBlock;

/// <summary>Contenu de la fiche patron (spec §7), mis en page A4 par la vue (PDF) ; <see cref="Watermark"/> en pied de chaque page.</summary>
public sealed record SheetDocument(string Title, IReadOnlyList<SheetBlock> Blocks, string? Watermark = null);

/// <summary>Construit la fiche à partir du patron conçu : textes traduits, rangs aux conventions, schémas choisis.</summary>
public static class PatternSheetBuilder
{
    private static TranslationService T => TranslationService.Current;

    public static string StartLine(DesignPart part, PatternType tech) =>
        part.Construction == Construction.Round && part.StartCount == 0
            ? T["Designer_Start_MagicRing"]
            : T.Format(tech == PatternType.Tricot ? "Designer_Start_CastOn" : "Designer_Start_Chain", part.StartCount);

    public static string? FormatDimensions(PartDimensions? d)
    {
        if (d is null) return null;
        if (d.WidthCm is not { } width || d.HeightCm is not { } height)
            return T.Format("Designer_Dimensions_Stitches", d.MaxStitches, d.Rows);
        static string Cm(double v) => v.ToString("0.0", CultureInfo.CurrentCulture);
        return T.Format(d.IsDiameter ? "Designer_Dimensions_Diameter" : "Designer_Dimensions_Width", Cm(width), Cm(height));
    }

    public static string? ChartNote(ChartModel? chart) => chart switch
    {
        null => null,
        { Slices: > 0 } c => T.Format("Designer_Chart_NoteSlice", c.Slices),
        { Mode: ChartMode.Round } => T["Designer_Chart_NoteRound"],
        { Mode: ChartMode.Rows } => T["Designer_Chart_NoteRows"],
        _ => T["Designer_Chart_NoteGrid"]
    };

    private static string? Hex(string? colorId) => YarnColors.All.FirstOrDefault(c => c.Id == colorId).Hex;

    /// <param name="imagePaths">Chemin des photos par id de document ; une photo absente est ignorée.</param>
    public static SheetDocument Build(string title, PatternType tech, PatternDesign design, IReadOnlyDictionary<Guid, string> imagePaths)
    {
        var blocks = new List<SheetBlock>();
        List<string> Paths(IEnumerable<Guid>? ids) => (ids ?? []).Where(imagePaths.ContainsKey).Select(id => imagePaths[id]).ToList();
        SheetParagraph Fact(string label, params SheetRun[] value) =>
            new([new SheetRun($"{label}   ", Tone: SheetTone.Muted), .. value]);

        if (string.IsNullOrWhiteSpace(title)) title = T["Designer_DefaultPatternName"];
        blocks.Add(new SheetTitle(T.EnumName(tech).ToUpperInvariant(), title));
        var photos = Paths(design.ImageIds);
        if (photos.Count > 0) blocks.Add(new SheetImages([photos[0]], Cover: true));
        if (!string.IsNullOrWhiteSpace(design.Description)) blocks.Add(new SheetParagraph([new SheetRun(design.Description.Trim())]));

        // matériel
        const string none = "—";
        blocks.Add(Fact(T["Designer_Sheet_Yarn"], new SheetRun(design.Yarn ?? none)));
        blocks.Add(Fact(T[tech == PatternType.Tricot ? "Designer_Sheet_Needles" : "Designer_Sheet_Hook"], new SheetRun(design.Tool ?? none)));
        blocks.Add(Fact(T["Designer_Sheet_GaugeLabel"], new SheetRun(design.Gauge is { } g
            ? T.Format(tech == PatternType.Crochet ? "Designer_Sheet_GaugeCrochet" : "Designer_Sheet_Gauge", g.Stitches, g.Rows)
            : none)));
        var colors = design.Parts.SelectMany(p => p.Rows).Select(r => r.Color).OfType<string>().Distinct()
            .Where(id => Hex(id) is not null).OrderBy(id => id).ToList();
        if (colors.Count > 0)
            blocks.Add(Fact(T["Designer_Sheet_Colors"],
                colors.Select((id, i) => new SheetRun($"{id} · {T[$"Designer_Color_{id}"]}{(i < colors.Count - 1 ? "   " : "")}", Dot: Hex(id))).ToArray()));

        var legend = PatternEngine.UsedStitches(design.Parts, tech);
        if (legend.Count > 0)
        {
            blocks.Add(new SheetHeading(T["Designer_Sheet_Legend"]));
            blocks.Add(new SheetLegend(tech, legend));
            blocks.Add(new SheetParagraph([new SheetRun(T["Designer_Sheet_LegendReminder"], Tone: SheetTone.Muted)], Small: true));
        }

        foreach (var part in design.Parts)
        {
            blocks.Add(new SheetHeading(part.Name));
            blocks.AddRange(Instructions(part, tech));
            var partPhotos = Paths(part.ImageIds);
            if (partPhotos.Count > 0) blocks.Add(new SheetImages(partPhotos));
        }

        var drawn = design.SchematicParts()
            .Select(p => (Part: p, Chart: ChartLayout.Build(p, tech)))
            .Where(x => x.Chart is not null)
            .ToList();
        if (drawn.Count > 0)
        {
            blocks.Add(new SheetHeading(T[drawn.Count > 1 ? "Designer_Sheet_Charts" : "Designer_Sheet_Chart"]));
            foreach (var (part, chart) in drawn)
            {
                var counts = PatternEngine.ComputePart(part, tech).Counts;
                blocks.Add(new SheetChart(part.Name, FormatDimensions(PatternEngine.Dimensions(counts, design.Gauge, part.Construction)),
                    ChartNote(chart), chart!, tech));
            }
        }

        if (photos.Count > 1) blocks.Add(new SheetImages(photos.Skip(1).ToList()));
        return new SheetDocument(title, blocks, T["Designer_Pdf_Watermark"]);
    }

    /// <summary>Ligne de départ puis « ● Rg 2 (A) : *1 ms, 1 aug ms* 6 fois (18 m.) », note en italique dessous.</summary>
    public static IEnumerable<SheetParagraph> Instructions(DesignPart part, PatternType tech)
    {
        yield return new SheetParagraph([new SheetRun(StartLine(part, tech), Italic: true)]);
        var computed = PatternEngine.ComputePart(part, tech);
        for (var i = 0; i < computed.Rows.Count; i++)
        {
            var r = computed.Rows[i];
            var row = part.Rows[i];
            var tone = r.Error is null ? SheetTone.Normal : SheetTone.Error;
            var label = r.IsRepeated ? T.Format("Designer_Row_LabelRange", r.First, r.Last) : T.Format("Designer_Row_Label", r.First);
            if (Hex(row.Color) is not null) label += $" ({row.Color})";
            yield return new SheetParagraph(
            [
                new SheetRun($"{label} : ", Bold: true, Tone: tone, Dot: Hex(row.Color)),
                new SheetRun($"{r.Written} ", Tone: tone),
                new SheetRun(T.Format("Designer_Sheet_Count", r.Count), Tone: r.Error is null ? SheetTone.Muted : SheetTone.Error),
                .. r.Error is null ? Array.Empty<SheetRun>() : [new SheetRun(" ⚠", Bold: true, Tone: SheetTone.Error)]
            ]);
            if (!string.IsNullOrWhiteSpace(row.Note))
                yield return new SheetParagraph([new SheetRun($"↳ {row.Note.Trim()}", Italic: true, Tone: SheetTone.Muted)], Indent: 12);
        }
    }
}
