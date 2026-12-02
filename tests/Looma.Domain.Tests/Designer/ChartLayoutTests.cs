// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;

namespace Looma.Domain.Tests.Designer;

/// <summary>Mise en page des diagrammes (spec §8, cas de §10).</summary>
public class ChartLayoutTests
{
    private static IReadOnlyList<ChartStitch> Lay(string text, int available, PatternType tech = PatternType.Crochet) =>
        ChartLayout.LayoutRow(PatternEngine.TryTally(RowNotation.Parse(text, tech).Items!, tech, available)!.Ops);

    private static DesignPart Part(Construction construction, int start, params (string Text, int Times)[] rows) =>
        PatternEngineTests.Part(construction, start, rows);

    private static ChartModel Build(Construction construction, int start, params (string Text, int Times)[] rows) =>
        ChartLayout.Build(Part(construction, start, rows), PatternType.Crochet)!;

    private static IEnumerable<double> Numbers(ChartModel m) =>
        new[] { m.ViewBox.X, m.ViewBox.Y, m.ViewBox.Width, m.ViewBox.Height }
            .Concat(m.Placed.SelectMany(p => p.B.Concat(p.T).Append(p.At)).SelectMany(q => new[] { q.X, q.Y }))
            .Concat(m.Cells.SelectMany(c => new[] { c.X, c.Y }))
            .Concat(m.Labels.SelectMany(l => new[] { l.X, l.Y }));

    private static readonly DesignPart BearHead = Part(Construction.Round, 0,
        ("6 ms", 1), ("6 aug ms", 1), ("(1 ms, aug ms) x6", 1), ("(2 ms, aug ms) x6", 1), ("24 ms", 4),
        ("(2 ms, dim ms) x6", 1), ("(1 ms, dim ms) x6", 1), ("6 dim ms", 1));

    [Fact]
    public void LayoutRow_IncreaseIsTwoStitchesOnOneBase()
    {
        var s = Lay("6 aug", 6);
        s.Should().HaveCount(6);
        s[1].Should().Be(new ChartStitch("aug ms", 2.5, 2, 1, 1));
        Lay("aug3 db", 1)[0].Should().Be(new ChartStitch("aug3 db", 1, 3, 0, 1));
    }

    [Fact]
    public void LayoutRow_DecreaseIsOneStitchOnSeveralBases()
    {
        Lay("1 dim", 2)[0].Should().Be(new ChartStitch("dim ms", 0, 1, 0.5, 2));
        Lay("dim3 br", 3)[0].Should().Be(new ChartStitch("dim3 br", 0, 1, 1, 3));
    }

    [Fact]
    public void LayoutRow_SkipsDrawNothing_PicotSitsBetweenStitches()
    {
        Lay("1 ms, 5 ml, 5 saut", 6).Select(x => (x.Abbr, x.Anchor)).Should()
            .Equal(("ms", 0), ("ml", null), ("ml", null), ("ml", null), ("ml", null), ("ml", null));
        Lay("2 ms, 1 picot", 2)[2].Should().Be(new ChartStitch("picot", 1.5, 0, null, 0));
        Lay("2 rab, 2 end", 4, PatternType.Tricot).Select(x => (x.Abbr, x.Pos)).Should().Equal(("end", 0), ("end", 1));
    }

    [Theory]
    [InlineData("(2 ms, aug ms) x6", 18, 6)]
    [InlineData("24 ms", 24, 24)]
    [InlineData("5 ms, 1 aug", 6, 1)]
    public void Symmetry_LargestIdenticalRepeat(string text, int before, int expected)
    {
        var t = PatternEngine.TryTally(RowNotation.Parse(text, PatternType.Crochet).Items!, PatternType.Crochet, before)!;
        ChartLayout.Symmetry(new RowLayout(t.Ops, before, t.Produces, null)).Should().Be(expected);
    }

    [Fact]
    public void Build_ChoosesModeFromTechniqueAndConstruction()
    {
        Build(Construction.Round, 0, ("6 ms", 1), ("6 aug", 1)).Mode.Should().Be(ChartMode.Round);
        Build(Construction.Round, 0, ("6 ms", 1), ("6 aug", 1), ("6 dim", 1)).Mode.Should().Be(ChartMode.Round);
        Build(Construction.Flat, 10, ("10 ms", 1)).Mode.Should().Be(ChartMode.Rows);
        var g = ChartLayout.Build(Part(Construction.Flat, 4, ("4 end", 1), ("2 end, 1 2ens", 1)), PatternType.Tricot)!;
        g.Mode.Should().Be(ChartMode.Grid);
        g.Cells.Should().HaveCount(7);
    }

    [Fact]
    public void Build_UnreadableRowBecomesErrorLabel()
    {
        var m = Build(Construction.Flat, 20, ("1 ml", 20), ("", 1), ("blabla", 1), ("20 ms", 1));
        m.Labels.Where(l => l.Kind == ChartLabelKind.Error).Select(l => l.Text).Should().Equal("Designer_Chart_EmptyRow", "blabla");
        Numbers(m).Should().OnlyContain(v => double.IsFinite(v));
    }

    [Fact]
    public void Build_WrongCountRowIsRedAndPiercedStraightDown()
    {
        var row2 = Build(Construction.Flat, 6, ("6 ms", 1), ("(2 br, 1 dim br) x3", 1)).Placed.Where(p => p.Row == 2).ToList();
        row2.Should().NotBeEmpty();
        row2.Should().OnlyContain(p => p.Error && p.B.Count == 1 && Math.Abs(p.B[0].X - p.At.X) < 1e-9);
    }

    [Fact]
    public void Build_FlaringRowGetsMoreHeight()
    {
        var m = Build(Construction.Flat, 6, ("6 ms", 1), ("3 dim", 1), ("3 ms", 1), ("3 aug", 1), ("6 aug", 1));
        double Top(int row) => m.Placed.Where(p => p.Row == row).SelectMany(p => p.T).Min(t => t.Y);
        double Base(int row) => m.Placed.Where(p => p.Row == row).SelectMany(p => p.B).Max(b => b.Y);
        (Base(5) - Top(5)).Should().BeGreaterThan(Base(3) - Top(3) + 0.5);
    }

    [Fact]
    public void Build_BearHeadIsAPizzaSliceOfSix()
    {
        var m = ChartLayout.Build(BearHead, PatternType.Crochet)!;
        m.Mode.Should().Be(ChartMode.Round);
        m.Slices.Should().Be(6);
        m.Sector.Should().NotBeNull();
        m.Labels.Single(l => l.Kind == ChartLabelKind.Note).Text.Should().Be("× 6");
        int Row(int n) => m.Placed.Count(p => p.Row == n);
        new[] { Row(1), Row(2), Row(3), Row(5) }.Should().Equal(6, 6, 2, 4);
        m.Rings.Select(r => r.Full).Should().Equal([true, true, .. Enumerable.Repeat(false, 9)]);
        Numbers(m).Should().OnlyContain(v => double.IsFinite(v));
    }

    [Fact]
    public void Build_TenRowsOrLessOrNoSymmetry_FullCircle()
    {
        Build(Construction.Round, 0, ("6 ms", 1), ("6 ms", 9)).Sector.Should().BeNull();
        Build(Construction.Round, 0, ("6 ms", 1), ("6 ms", 1), ("5 ms, 1 aug", 1), ("7 ms", 9)).Sector.Should().BeNull();
        Build(Construction.Round, 0, ("6 ms", 1), ("(1 ms, aug ms) x3", 1), ("9 ms", 2)).Slices.Should().Be(0); // oreille
    }

    [Fact]
    public void Build_NoRows_NoChart() =>
        ChartLayout.Build(Part(Construction.Flat, 10), PatternType.Crochet).Should().BeNull();

    [Fact]
    public void Build_ExamplesHaveFiniteCoordinates()
    {
        var coaster = Part(Construction.Round, 0, ("12 br", 1), ("(1 mc, aug5 br) x6", 1), ("(1 ms, 5 ml, 5 saut) x6", 1),
            ("(1 ms, 2 saut, aug7 br, 2 saut) x6", 1), ("(3 ms, aug ms) x12", 1), ("(1 br, 1 ml, 1 saut) x30", 1),
            ("(2 ms, 1 picot) x30, \"arrêter le fil\"", 1));
        var hat = Part(Construction.Round, 96, ("(2 end, 2 env) xfin", 12), ("(1 end) xfin", 30), ("(6 end, 2ens) xfin", 1));
        foreach (var (part, tech) in new[] { (coaster, PatternType.Crochet), (BearHead, PatternType.Crochet), (hat, PatternType.Tricot) })
            Numbers(ChartLayout.Build(part, tech)!).Should().OnlyContain(v => double.IsFinite(v));
    }

    [Fact]
    public void Symbols_EveryDrawnStitchHasASymbol()
    {
        foreach (var tech in new[] { PatternType.Crochet, PatternType.Tricot })
        foreach (var s in Stitches.For(tech).Where(s => s.Abbr is not ("saut" or "rab")))
            ChartSymbols.Of(tech, s.Abbr).Should().NotBeNull($"{tech} {s.Abbr}");

        foreach (var b in Stitches.IncDecBases)
        foreach (var a in new[] { $"aug {b}", $"dim3 {b}" })
            ChartSymbols.Of(PatternType.Crochet, a).Should().BeOfType<StemSymbol>().Which.Stem.Should().BeTrue();
    }
}
