// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;

namespace Looma.Domain.Designer;

/// <summary>Un rang saisi après calcul ; <see cref="First"/>..<see cref="Last"/> = rangs physiques couverts.</summary>
public sealed record ComputedRow(Guid RowId, int First, int Last, string Written, int Count, NotationError? Error)
{
    public bool IsRepeated => Last > First;
}

/// <summary>Un rang physique : points dépliés (null si illisible), mailles avant / après, couleur — pour les diagrammes.</summary>
public sealed record RowLayout(IReadOnlyList<StitchDef>? Ops, int Before, int Count, string? Color);

/// <summary><see cref="Counts"/>[0] = mailles de départ, puis une entrée par rang physique.</summary>
public sealed record ComputedPart(
    IReadOnlyList<ComputedRow> Rows,
    IReadOnlyList<int> Counts,
    IReadOnlyList<int> ErrorRows,
    IReadOnlyList<RowLayout> Layout);

/// <summary>Largeur (diamètre en rond) et hauteur en cm, null sans échantillon.</summary>
public sealed record PartDimensions(int MaxStitches, int Rows, double? WidthCm, double? HeightCm, bool IsDiameter);

public sealed record RowTally(IReadOnlyList<StitchDef> Ops, int Consumes, int Produces);

/// <summary>Moteur de comptage des mailles (spec « création de patron » §5).</summary>
public static class PatternEngine
{
    public const int MaxOps = 5000;

    private static NotationException TooLong() => NotationException.Of("Designer_Errors_RowTooLong", MaxOps);

    private static List<StitchDef> Repeat(List<StitchDef> ops, int n)
    {
        if ((long)ops.Count * n > MaxOps) throw TooLong();
        var result = new List<StitchDef>(ops.Count * n);
        for (var k = 0; k < n; k++) result.AddRange(ops);
        return result;
    }

    /// <summary>
    /// Déplie les éléments en points élémentaires. <paramref name="available"/> = mailles disponibles
    /// au niveau du rang (sert à résoudre « xfin »), null dans un groupe.
    /// </summary>
    internal static List<StitchDef> Expand(IReadOnlyList<NotationItem> items, PatternType tech, int? available)
    {
        var chunks = new List<List<StitchDef>>();
        var fillAt = -1;
        List<StitchDef> fillOps = [];
        foreach (var it in items)
        {
            switch (it)
            {
                case StitchItem s:
                    if (s.Count > MaxOps) throw TooLong();
                    var def = Stitches.Find(tech, s.Abbr) ?? throw NotationException.Of("Designer_Errors_UnknownStitch", s.Abbr,
                        string.Join(", ", Stitches.For(tech).Select(x => x.Abbr)));
                    chunks.Add(Enumerable.Repeat(def, s.Count).ToList());
                    break;
                case RepeatItem { Times: { } times } r:
                    chunks.Add(Repeat(Expand(r.Items, tech, null), times));
                    break;
                case RepeatItem r:
                    if (available is null) throw NotationException.Of("Designer_Errors_FillOnlyAtRowLevel");
                    if (fillAt >= 0) throw NotationException.Of("Designer_Errors_SingleFill");
                    fillOps = Expand(r.Items, tech, null);
                    if (fillOps.Sum(o => o.Consumes) == 0) throw NotationException.Of("Designer_Errors_FillConsumesNothing");
                    fillAt = chunks.Count;
                    chunks.Add([]);
                    break;
            }
        }
        if (fillAt >= 0 && available is { } avail)
        {
            var per = fillOps.Sum(o => o.Consumes);
            var rest = avail - chunks.SelectMany(c => c).Sum(o => o.Consumes);
            if (rest < 0 || rest % per != 0) throw NotationException.Of("Designer_Errors_FillUneven", per, rest);
            chunks[fillAt] = Repeat(fillOps, rest / per);
        }
        var ops = chunks.SelectMany(c => c).ToList();
        if (ops.Count > MaxOps) throw TooLong();
        return ops;
    }

    internal static RowTally Tally(IReadOnlyList<NotationItem> items, PatternType tech, int? available)
    {
        var ops = Expand(items, tech, available);
        return new RowTally(ops, ops.Sum(o => o.Consumes), ops.Sum(o => o.Produces));
    }

    /// <summary>Compte un rang sur <paramref name="available"/> mailles ; null si le dépliage échoue.</summary>
    public static RowTally? TryTally(IReadOnlyList<NotationItem> items, PatternType tech, int available)
    {
        try { return Tally(items, tech, available); }
        catch (NotationException) { return null; }
    }

    /// <summary>
    /// Calcule chaque rang à partir des mailles de départ : un rang doit consommer exactement les mailles disponibles
    /// (sauf sur 0 maille = cercle magique). Le nombre obtenu est reporté même en cas d'erreur.
    /// </summary>
    public static ComputedPart ComputePart(DesignPart part, PatternType tech)
    {
        var count = part.StartCount;
        var n = 0;
        var counts = new List<int> { count };
        var rows = new List<ComputedRow>();
        var errorRows = new List<int>();
        var layout = new List<RowLayout>();
        foreach (var row in part.Rows)
        {
            var times = Math.Max(1, row.Times);
            var first = n + 1;
            n += times;
            var parsed = RowNotation.Parse(row.Text, tech);
            NotationError? error = null;
            for (var k = 0; k < times; k++)
            {
                var before = count;
                IReadOnlyList<StitchDef>? ops = null;
                var passError = parsed.Error;
                if (parsed.Items is { } items)
                {
                    try
                    {
                        var t = Tally(items, tech, count);
                        ops = t.Ops;
                        if (count != 0 && t.Consumes != count)
                            passError = times > 1
                                ? new NotationError("Designer_Errors_CountMismatchRow", [t.Consumes, count, first + k])
                                : new NotationError("Designer_Errors_CountMismatch", [t.Consumes, count]);
                        count = t.Produces;
                    }
                    catch (NotationException e)
                    {
                        passError = e.Error;
                    }
                }
                if (passError is not null)
                {
                    errorRows.Add(first + k);
                    error ??= passError;
                }
                counts.Add(count);
                layout.Add(new RowLayout(ops, before, count, row.Color));
            }
            rows.Add(new ComputedRow(row.Id, first, n,
                parsed.Items is { } written ? RowNotation.Describe(written) : row.Text, count, error));
        }
        return new ComputedPart(rows, counts, errorRows, layout);
    }

    /// <summary>Dimensions d'une partie à partir de <see cref="ComputedPart.Counts"/> ; null sans rang.</summary>
    public static PartDimensions? Dimensions(IReadOnlyList<int> counts, Gauge? gauge, Construction construction)
    {
        var rows = counts.Count - 1;
        if (rows < 1) return null;
        var max = counts.Skip(1).Max();
        var round = construction == Construction.Round;
        if (gauge is not { Stitches: > 0, Rows: > 0 }) return new PartDimensions(max, rows, null, null, round);
        var width = (double)max / gauge.Stitches * 10;
        return new PartDimensions(max, rows, round ? width / Math.PI : width, (double)rows / gauge.Rows * 10, round);
    }

    /// <summary>Légende : points du dictionnaire dans son ordre, puis augmentations / diminutions dans l'ordre d'apparition.</summary>
    public static IReadOnlyList<StitchDef> UsedStitches(IEnumerable<DesignPart> parts, PatternType tech)
    {
        var used = new List<string>();
        void Walk(IEnumerable<NotationItem> items)
        {
            foreach (var it in items)
            {
                if (it is StitchItem s && !used.Contains(s.Abbr)) used.Add(s.Abbr);
                else if (it is RepeatItem r) Walk(r.Items);
            }
        }
        foreach (var row in parts.SelectMany(p => p.Rows))
            if (RowNotation.Parse(row.Text, tech).Items is { } items) Walk(items);

        var known = Stitches.For(tech);
        return known.Where(s => used.Contains(s.Abbr))
            .Concat(used.Where(a => known.All(s => s.Abbr != a)).Select(a => Stitches.Find(tech, a)!))
            .ToList();
    }
}
