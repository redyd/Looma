// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Localization;

namespace Looma.Domain.Designer;

public readonly record struct ChartPoint(double X, double Y);

/// <summary>
/// Un symbole dans un rang, en « unités maille » (0 = première maille) : <see cref="Pos"/>/<see cref="Width"/> = où il se dessine,
/// <see cref="Anchor"/>/<see cref="Span"/> = où il est piqué dans le rang précédent (null : sans maille de base, ex. ml, picot).
/// </summary>
public sealed record ChartStitch(string Abbr, double Pos, int Width, double? Anchor, int Span);

/// <summary>Un symbole placé : <see cref="B"/> = mailles de base, <see cref="T"/> = sommets, <see cref="At"/>/<see cref="Tan"/> = position et direction du rang.</summary>
public sealed record PlacedStitch(
    string Abbr, IReadOnlyList<ChartPoint> B, IReadOnlyList<ChartPoint> T, ChartPoint At, ChartPoint Tan, int Row, string? Color, bool Error);

/// <summary>Case de la grille tricot (coin haut-gauche, 1 × 1).</summary>
public sealed record ChartCell(double X, double Y, string Abbr, int Row, string? Color, bool Error);

public enum ChartLabelKind { Number, Error, Note }

/// <summary><see cref="Row"/> = rang auquel se rapporte le libellé (0 = aucun), pour la mise en évidence.</summary>
public sealed record ChartLabel(double X, double Y, string Text, ChartLabelKind Kind, int Row);

/// <summary>Guide du mode rond ; arc limité au secteur si non <see cref="Full"/>.</summary>
public sealed record ChartRing(double R, int Row, bool Full);

public enum ChartMode { Round, Rows, Grid }

/// <summary>
/// Modèle pur d'un diagramme (spec §8) en unités « maille », y vers le bas. <see cref="Slices"/> = K de la part de pizza (0 sinon),
/// <see cref="Sector"/> = angles de début et de fin de la part.
/// </summary>
public sealed record ChartModel(
    ChartMode Mode,
    IReadOnlyList<PlacedStitch> Placed,
    IReadOnlyList<ChartCell> Cells,
    IReadOnlyList<ChartLabel> Labels,
    IReadOnlyList<ChartRing> Rings,
    (double Start, double End)? Sector,
    IReadOnlyList<(ChartPoint A, ChartPoint B)> Cuts,
    ChartPoint? Magic,
    (double X, double Y, double Width, double Height) ViewBox,
    int Slices);

/// <summary>Mise en page des diagrammes (port de chart.ts du prototype).</summary>
public static class ChartLayout
{
    /// <summary>Au-delà de ce nombre de rangs, un rond est dessiné en part de pizza.</summary>
    public const int PizzaFrom = 10;

    private const double MinArc = 0.62; // place minimale d'une maille sur un cercle

    public static IReadOnlyList<ChartStitch> LayoutRow(IReadOnlyList<StitchDef> ops)
    {
        var res = new List<ChartStitch>();
        var baseAt = 0;
        var outAt = 0;
        foreach (var d in ops)
        {
            var c = d.Consumes;
            if (d.Produces == 0)
            {
                // picot : décoratif, entre deux mailles ; saut / rabat : rien à dessiner
                if (c == 0) res.Add(new ChartStitch(d.Abbr, outAt - 0.5, 0, null, 0));
            }
            else
            {
                res.Add(new ChartStitch(d.Abbr, outAt + (d.Produces - 1) / 2.0, d.Produces, c > 0 ? baseAt + (c - 1) / 2.0 : null, c));
                outAt += d.Produces;
            }
            baseAt += c;
        }
        return res;
    }

    /// <summary>
    /// Ordre de symétrie : plus grand k tel que le rang est k fois la même suite de points
    /// et que les mailles avant / après se partagent en k. Rang illisible : 1.
    /// </summary>
    public static int Symmetry(RowLayout l)
    {
        if (l.Ops is not { } ops) return 1;
        for (var k = ops.Count; k >= 2; k--)
        {
            if (ops.Count % k != 0 || l.Count % k != 0 || l.Before % k != 0) continue;
            var p = ops.Count / k;
            var same = true;
            for (var i = p; i < ops.Count && same; i++) same = ops[i].Abbr == ops[i % p].Abbr;
            if (same) return k;
        }
        return 1;
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    private static IEnumerable<double> Spread(double center, int n)
    {
        n = Math.Max(1, n);
        for (var k = 0; k < n; k++) yield return center - (n - 1) / 2.0 + k;
    }

    /// <summary>Diagramme d'une partie ; null si elle n'a pas de rang.</summary>
    public static ChartModel? Build(DesignPart part, PatternType tech)
    {
        var c = PatternEngine.ComputePart(part, tech);
        if (c.Layout.Count == 0) return null;

        var rowIndex = part.Rows.SelectMany((r, i) => Enumerable.Repeat(i, Math.Max(1, r.Times))).ToList();
        string RowText(int n) => part.Rows[rowIndex[n - 1]].Text.Trim() is { Length: > 0 } t ? t : Localizer.Get("Designer_Chart_EmptyRow");
        double H(string abbr) => Stitches.Find(tech, abbr)?.H ?? 1;
        bool IsError(int n) => c.ErrorRows.Contains(n);

        var placed = new List<PlacedStitch>();
        var cells = new List<ChartCell>();
        var labels = new List<ChartLabel>();
        var rings = new List<ChartRing>();
        var maxCount = Math.Max(1, Math.Max(part.StartCount, c.Layout.Max(l => l.Count)));
        var rowsCount = c.Layout.Count;

        if (tech == PatternType.Tricot)
        {
            for (var i = 0; i < rowsCount; i++)
            {
                var l = c.Layout[i];
                int n = i + 1, y = -n;
                var error = IsError(n);
                labels.Add(new ChartLabel(maxCount + 0.4, y + 0.5, n.ToString(), ChartLabelKind.Number, n));
                if (l.Ops is null)
                {
                    labels.Add(new ChartLabel(maxCount / 2.0, y + 0.5, RowText(n), ChartLabelKind.Error, n));
                    continue;
                }
                var x0 = (maxCount - l.Count) / 2.0;
                foreach (var s in LayoutRow(l.Ops))
                foreach (var p in Spread(s.Pos, s.Width))
                    cells.Add(new ChartCell(x0 + p, y, s.Abbr, n, l.Color, error));
            }
            return new ChartModel(ChartMode.Grid, placed, cells, labels, rings, null, [], null,
                (-0.5, -rowsCount - 0.5, maxCount + 2.5, rowsCount + 1), 0);
        }

        // Rond (pseudo-3D) : toujours des anneaux concentriques, même quand ça diminue.
        // Au-delà de PizzaFrom rangs, les rangs ≥ 3 ne sont dessinés que sur 1/K du cercle (K = symétrie commune).
        var round = part.Construction == Construction.Round;
        var k = round && rowsCount > PizzaFrom ? c.Layout.Skip(2).Aggregate(0, (g, l) => Gcd(g, Symmetry(l))) : 0;
        var pizza = k >= 2;
        var offset = pizza ? -Math.PI / k : 0; // part centrée en haut
        double Angle(double pos, int count) => -Math.PI / 2 + offset + 2 * Math.PI * (pos + 0.5) / Math.Max(1, count);
        (double, double)? sector = pizza ? (-Math.PI / 2 + offset, -Math.PI / 2 - offset) : null;
        bool InSlice(int n, double pos, int count) =>
            !pizza || n <= 2 || (pos + 0.5 > 1e-9 && pos + 0.5 <= (double)count / k + 1e-9);
        ChartPoint P(double r, double pos, int count) => round
            ? new ChartPoint(r * Math.Cos(Angle(pos, count)), r * Math.Sin(Angle(pos, count)))
            : new ChartPoint(pos - (count - 1) / 2.0, -r);
        ChartPoint Tangent(double pos, int count) => round
            ? new ChartPoint(-Math.Sin(Angle(pos, count)), Math.Cos(Angle(pos, count)))
            : new ChartPoint(1, 0);
        double MinR(int count) => round ? count * MinArc / (2 * Math.PI) : 0;
        var halfW = maxCount / 2.0;

        // base : cercle magique, anneau ou chaînette de départ
        var r0 = part.StartCount > 0 ? Math.Max(round ? 0.7 : 0.45, MinR(part.StartCount)) : round ? 0.45 : 0.35;
        ChartPoint? magic = part.StartCount == 0 ? new ChartPoint(0, round ? 0 : -0.1) : null;
        for (var i = 0; i < part.StartCount; i++)
            placed.Add(new PlacedStitch("ml", [], [], P(round ? r0 : 0, i, part.StartCount), Tangent(i, part.StartCount), 0, null, false));

        var R = r0;
        var sliceFrom = 0.0; // rayon où commence la part
        for (var i = 0; i < rowsCount; i++)
        {
            var l = c.Layout[i];
            var n = i + 1;
            var error = IsError(n);
            var rIn = R;
            if (n == 3) sliceFrom = rIn;
            if (l.Ops is null)
            {
                labels.Add(new ChartLabel(0, -(rIn + 0.6), RowText(n), ChartLabelKind.Error, n));
                var at = round ? P(rIn + 0.6, -0.5, 1) : new ChartPoint(-halfW - 1.2, -(rIn + 0.6));
                labels.Add(new ChartLabel(at.X, at.Y, n.ToString(), ChartLabelKind.Number, n));
                R = rIn + 1.2;
                continue;
            }

            var stitches = LayoutRow(l.Ops);
            var tallest = Math.Max(1, stitches.Select(s => H(s.Abbr)).DefaultIfEmpty(0).Max());
            var rowH = tallest;
            if (!round && !error && l.Before > 0)
            {
                // en rangs, les mailles d'un rang qui s'évase ou se resserre penchent : plus de hauteur pour garder les jambes lisibles
                var slant = stitches.Where(s => s.Anchor is not null)
                    .SelectMany(s => Spread(s.Pos, s.Width).Select(p => Math.Abs(p - (l.Count - 1) / 2.0 - (s.Anchor!.Value - (l.Before - 1) / 2.0))))
                    .DefaultIfEmpty(0).Max();
                rowH = Math.Max(rowH, slant * 0.75);
            }
            var rOut = Math.Max(rIn + rowH + 0.4, MinR(l.Count));
            foreach (var s in stitches)
            {
                if (!InSlice(n, s.Pos, l.Count)) continue;
                var top = rIn + (rOut - rIn - 0.3) * (H(s.Abbr) / tallest);
                var T = Spread(s.Pos, s.Width).Select(p => P(top, p, l.Count)).ToList();
                // cercle magique (rien dessous), point sans base ou rang en erreur (bases fausses) : on pique juste sous le point
                var B = s.Anchor is null || l.Before == 0 || error
                    ? [P(rIn, s.Pos, l.Count)]
                    : Spread(s.Anchor.Value, s.Span).Select(p => P(rIn, p, l.Before)).ToList();
                var at = P(rIn + (s.Abbr == "picot" ? 0.3 : 0.45), s.Pos, l.Count);
                placed.Add(new PlacedStitch(s.Abbr, B, T, at, Tangent(s.Pos, l.Count), n, l.Color, error));
            }
            if (round) rings.Add(new ChartRing(rOut - 0.1, n, !pizza || n <= 2));
            // numéro : juste avant la première maille (en part de pizza, le long du bord gauche de la part)
            var mid = (rIn + rOut) / 2;
            var label = round
                ? P(mid, pizza && n > 2 ? -0.5 - 0.5 * l.Count / (2 * Math.PI * mid) : -0.5, l.Count)
                : new ChartPoint(-halfW - 1.2, -mid);
            labels.Add(new ChartLabel(label.X, label.Y, n.ToString(), ChartLabelKind.Number, n));
            R = rOut;
        }

        if (!round)
            return new ChartModel(ChartMode.Rows, placed, cells, labels, rings, null, [], magic,
                (-halfW - 2, -R - 0.8, 2 * halfW + 3, R + 1.6), 0);
        if (!pizza)
        {
            var m = R + 0.7;
            return new ChartModel(ChartMode.Round, placed, cells, labels, rings, null, [], magic, (-m, -m, 2 * m, 2 * m), 0);
        }

        static ChartPoint Edge(double a, double r) => new(r * Math.Cos(a), r * Math.Sin(a));
        var (s0, s1) = sector!.Value;
        List<(ChartPoint, ChartPoint)> cuts = [(Edge(s0, sliceFrom), Edge(s0, R)), (Edge(s1, sliceFrom), Edge(s1, R))];
        var note = Edge(-Math.PI / 2, R + 0.9);
        labels.Add(new ChartLabel(note.X, note.Y, $"× {k}", ChartLabelKind.Note, 0));
        var pts = placed.SelectMany(p => p.B.Concat(p.T).Append(p.At))
            .Concat(labels.Select(l => new ChartPoint(l.X, l.Y)))
            .Concat(cuts.SelectMany(cut => new[] { cut.Item1, cut.Item2 }))
            .Concat([Edge(-Math.PI / 2, R), new ChartPoint(-sliceFrom, sliceFrom), new ChartPoint(sliceFrom, -sliceFrom)])
            .ToList();
        double bx = pts.Min(p => p.X) - 1, by = pts.Min(p => p.Y) - 1;
        return new ChartModel(ChartMode.Round, placed, cells, labels, rings, sector, cuts, magic,
            (bx, by, pts.Max(p => p.X) + 1 - bx, pts.Max(p => p.Y) + 1 - by), k);
    }
}
