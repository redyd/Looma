// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Globalization;
using Looma.Domain.Core;

namespace Looma.Domain.Designer;

/// <summary>Tracé de taille fixe posé à la fraction <see cref="T"/> d'une tige (0 = sommet, 1 = base).</summary>
public sealed record SymbolMark(string Path, double T, bool Fill = false);

/// <summary>
/// Symbole de diagramme, en unités « maille », tracés au format SVG (path data) :
/// <list type="bullet">
/// <item><see cref="StemSymbol"/> : étiré entre la maille de base et son sommet ; repère des marques : x à droite de la tige, y vers la base.</item>
/// <item><see cref="PointSymbol"/> : posé sur le rang (ml, picot) ; x le long du rang, y vers l'extérieur.</item>
/// <item><see cref="CellSymbol"/> : tricot, dans une case 1 × 1 centrée sur (0, 0).</item>
/// </list>
/// </summary>
public abstract record SymbolDef;

public sealed record StemSymbol(bool Stem, IReadOnlyList<SymbolMark> Marks) : SymbolDef;

public sealed record PointSymbol(string Path, bool Fill = false) : SymbolDef;

public sealed record CellSymbol(string Path, bool Fill = false) : SymbolDef;

/// <summary>Bibliothèque vectorielle des symboles (conventions des diagrammes publiés, spec §8.1).</summary>
public static class ChartSymbols
{
    private const string X = "M-0.2,-0.2 L0.2,0.2 M-0.2,0.2 L0.2,-0.2";
    private const string Bar = "M-0.26,0 L0.26,0";
    private const string Slash = "M-0.2,0.1 L0.2,-0.1";
    private const string Cup = "M-0.2,-0.06 Q0,0.16 0.2,-0.06"; // brin arrière : ∪ sous la maille
    private const string Cap = "M-0.2,0.08 Q0,-0.14 0.2,0.08"; // brin avant : ∩ sous la maille
    private const string Hook = "M0,0 C0.3,0 0.3,-0.34 0,-0.34"; // relief : crochet autour de la maille de base

    private static string F(double v) => v.ToString(CultureInfo.InvariantCulture);
    private static string Circle(double r, double cx = 0, double cy = 0) =>
        $"M{F(cx - r)},{F(cy)} a{F(r)},{F(r)} 0 1,0 {F(2 * r)},0 a{F(r)},{F(r)} 0 1,0 {F(-2 * r)},0";
    private static string Ellipse(double rx, double ry) =>
        $"M{F(-rx)},0 a{F(rx)},{F(ry)} 0 1,0 {F(2 * rx)},0 a{F(rx)},{F(ry)} 0 1,0 {F(-2 * rx)},0";

    private static readonly SymbolMark XMid = new(X, 0.5);
    private static readonly SymbolMark BarTop = new(Bar, 0);
    private static readonly SymbolMark SlashMid = new(Slash, 0.5);

    public static readonly IReadOnlyDictionary<string, SymbolDef> Crochet = new Dictionary<string, SymbolDef>
    {
        ["ml"] = new PointSymbol(Ellipse(0.32, 0.15)),
        ["picot"] = new PointSymbol($"{Circle(0.17, 0, 0.22)} M0,0.05 L0,-0.1"),
        ["mc"] = new StemSymbol(false, [new SymbolMark(Ellipse(0.13, 0.1), 0.5, true)]),
        ["ms"] = new StemSymbol(false, [XMid]),
        ["db"] = new StemSymbol(true, [BarTop]),
        ["br"] = new StemSymbol(true, [BarTop, SlashMid]),
        ["msar"] = new StemSymbol(false, [XMid, new SymbolMark(Cup, 0.95)]),
        ["msav"] = new StemSymbol(false, [XMid, new SymbolMark(Cap, 0.95)]),
        ["brrav"] = new StemSymbol(true, [BarTop, SlashMid, new SymbolMark(Hook, 1)]),
        ["brrar"] = new StemSymbol(true, [BarTop, SlashMid, new SymbolMark("M0,0 C-0.3,0 -0.3,-0.34 0,-0.34", 1)]),
        ["écr"] = new StemSymbol(false, [XMid, new SymbolMark("M-0.22,0 Q-0.11,-0.12 0,0 T0.22,0", 0.05)]),
        ["pop"] = new StemSymbol(true, [BarTop, new SymbolMark(Ellipse(0.24, 0.42), 0.5)])
    };

    public static readonly IReadOnlyDictionary<string, SymbolDef> Tricot = new Dictionary<string, SymbolDef>
    {
        ["end"] = new CellSymbol(""), // case vide = maille endroit (convention)
        ["env"] = new CellSymbol("M-0.3,0 L0.3,0"),
        ["jeté"] = new CellSymbol(Circle(0.24)),
        ["2ens"] = new CellSymbol("M-0.3,0.3 L0.3,-0.3"),
        ["surjet"] = new CellSymbol("M-0.3,-0.3 L0.3,0.3"),
        ["3ens"] = new CellSymbol("M-0.3,0.3 L0,-0.3 L0.3,0.3 M0,-0.3 L0,0.3"),
        ["aug"] = new CellSymbol("M-0.25,-0.3 L0,0 L0.25,-0.3 M0,0 L0,0.3"),
        ["glis"] = new CellSymbol("M-0.25,-0.3 L0,0.3 L0.25,-0.3"),
        ["torse"] = new CellSymbol("M0,0.32 L0,-0.02 C0,-0.34 -0.28,-0.32 -0.28,-0.14 C-0.28,0.04 0.28,0.04 0.28,-0.14 C0.28,-0.32 0,-0.34 0,-0.02")
    };

    /// <summary>aug N / dim N : le symbole de la maille de base, avec tige (jambes en éventail ou convergentes).</summary>
    public static SymbolDef? Of(PatternType technique, string abbr)
    {
        var table = technique switch
        {
            PatternType.Crochet => Crochet,
            PatternType.Tricot => Tricot,
            _ => null
        };
        if (table is null) return null;
        var inc = technique == PatternType.Crochet ? Stitches.ParseIncDec(abbr) : null;
        var def = table.GetValueOrDefault(inc?.Base ?? abbr);
        return inc is not null && def is StemSymbol stem ? stem with { Stem = true } : def;
    }
}
