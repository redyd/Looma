// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;

namespace Looma.Domain.Tests.Designer;

public class PatternEngineTests
{
    private const PatternType Crochet = PatternType.Crochet;
    private const PatternType Tricot = PatternType.Tricot;

    internal static DesignPart Part(Construction construction, int start, params (string Text, int Times)[] rows) =>
        new(Guid.NewGuid(), "P", construction, start, rows.Select(r => new DesignRow(Guid.NewGuid(), r.Text, r.Times)).ToList());

    internal static DesignPart Part(Construction construction, int start, params string[] rows) =>
        Part(construction, start, rows.Select(r => (r, 1)).ToArray());

    [Fact]
    public void ComputePart_AmigurumiBall()
    {
        var c = PatternEngine.ComputePart(Part(Construction.Round, 0,
            ("6 ms", 1), ("6 aug", 1), ("(1 ms, 1 aug) x6", 1), ("18 ms", 2), ("(1 ms, 1 dim) x6", 1), ("6 dim", 1)), Crochet);

        c.Counts.Should().Equal(0, 6, 12, 18, 18, 18, 12, 6);
        c.Rows.Select(r => (r.First, r.Last)).Should().Equal((1, 1), (2, 2), (3, 3), (4, 5), (6, 6), (7, 7));
        c.Rows[2].Written.Should().Be("*1 ms, 1 aug ms* Designer_Notation_Times: 6");
        c.ErrorRows.Should().BeEmpty();
    }

    [Fact]
    public void ComputePart_FlagsWrongCount()
    {
        var c = PatternEngine.ComputePart(Part(Construction.Flat, 20, "18 end"), Tricot);
        c.Rows[0].Error.Should().Be(new NotationError("Designer_Errors_CountMismatch", [18, 20]));
        c.ErrorRows.Should().Equal(1);
    }

    [Fact]
    public void ComputePart_RepeatedRowErrorNamesThePhysicalRow()
    {
        var c = PatternEngine.ComputePart(Part(Construction.Flat, 20, ("18 end", 1), ("10 end", 2)), Tricot);
        c.Rows[1].Error.Should().Be(new NotationError("Designer_Errors_CountMismatchRow", [10, 18, 2]));
        c.ErrorRows.Should().Equal(1, 2); // le 2e passage repart des 10 m. obtenues : il tombe juste
    }

    [Fact]
    public void ComputePart_ResolvesUntilEnd()
    {
        PatternEngine.ComputePart(Part(Construction.Flat, 20, "(2 end, 2 env) xfin"), Tricot).Counts.Should().Equal(20, 20);
        PatternEngine.ComputePart(Part(Construction.Flat, 10, "1 end, (2ens) xfin, 1 end"), Tricot).Counts.Should().Equal(10, 6);
        PatternEngine.ComputePart(Part(Construction.Flat, 22, "(2 end, 2 env) xfin"), Tricot).Rows[0].Error
            .Should().Be(new NotationError("Designer_Errors_FillUneven", [4, 22]));
    }

    [Theory]
    [InlineData("(1 end) xfin, (1 env) xfin", "Designer_Errors_SingleFill")]
    [InlineData("((1 end) xfin) x2", "Designer_Errors_FillOnlyAtRowLevel")]
    [InlineData("(jeté) xfin", "Designer_Errors_FillConsumesNothing")]
    public void ComputePart_UntilEndRules(string row, string key) =>
        PatternEngine.ComputePart(Part(Construction.Flat, 10, row), Tricot).Rows[0].Error!.Key.Should().Be(key);

    [Fact]
    public void ComputePart_GenericIncDecAndNotes()
    {
        var c = PatternEngine.ComputePart(Part(Construction.Round, 0,
            "6 ms", "(aug3 db) x6", "(dim3 br) x6", "2 ms, \"changer de couleur\", (dim mc) x2", "aug5 ms, 3 ms"), Crochet);
        c.Counts.Should().Equal(0, 6, 18, 6, 4, 8);
        c.ErrorRows.Should().BeEmpty();
        c.Rows[3].Written.Should().Be("2 ms, changer de couleur, *1 dim mc* Designer_Notation_Times: 2");
    }

    [Fact]
    public void ComputePart_EmptyPart()
    {
        var c = PatternEngine.ComputePart(Part(Construction.Flat, 20, Array.Empty<string>()), Tricot);
        c.Rows.Should().BeEmpty();
        c.Counts.Should().Equal(20);
        c.Layout.Should().BeEmpty();
    }

    [Fact]
    public void ComputePart_ErrorDoesNotPropagate()
    {
        var c = PatternEngine.ComputePart(Part(Construction.Flat, 20, "18 end", "18 end"), Tricot);
        c.ErrorRows.Should().Equal(1);
        c.Counts.Should().Equal(20, 18, 18);
    }

    [Fact]
    public void ComputePart_KeepsUnreadableText()
    {
        var row = PatternEngine.ComputePart(Part(Construction.Flat, 20, "blabla"), Tricot).Rows[0];
        row.Written.Should().Be("blabla");
        row.Error.Should().NotBeNull();
    }

    [Theory]
    [InlineData("(1 ms) x100000")]
    [InlineData("99999999999 ms")]
    [InlineData("((1 ms) x1000) x1000")]
    public void ComputePart_RejectsHugeRows(string row) =>
        PatternEngine.ComputePart(Part(Construction.Flat, 10, row), Crochet).Rows[0].Error!.Key.Should().Be("Designer_Errors_RowTooLong");

    [Fact]
    public void ComputePart_LayoutPerPhysicalRow()
    {
        var p = Part(Construction.Round, 0, ("6 ms", 1), ("6 ms", 2));
        p = p with { Rows = [p.Rows[0], p.Rows[1] with { Color = "B" }] };
        var layout = PatternEngine.ComputePart(p, Crochet).Layout;
        layout.Select(l => (l.Before, l.Count, l.Color)).Should().Equal((0, 6, null), (6, 6, "B"), (6, 6, "B"));
        layout[0].Ops.Should().HaveCount(6);
    }

    [Fact]
    public void Dimensions_WithAndWithoutGauge()
    {
        var flat = PatternEngine.Dimensions([20, 20, 20], new Gauge(20, 30), Construction.Flat)!;
        flat.WidthCm.Should().BeApproximately(10, 1e-9);
        flat.HeightCm.Should().BeApproximately(0.667, 1e-3);

        var round = PatternEngine.Dimensions([0, 6, 12], new Gauge(20, 20), Construction.Round)!;
        round.IsDiameter.Should().BeTrue();
        round.WidthCm.Should().BeApproximately(1.91, 1e-2);
        round.HeightCm.Should().BeApproximately(1, 1e-9);

        PatternEngine.Dimensions([0, 6, 12], null, Construction.Round)
            .Should().Be(new PartDimensions(12, 2, null, null, true));
        PatternEngine.Dimensions([20, 20], new Gauge(0, 0), Construction.Flat)!.WidthCm.Should().BeNull();
        PatternEngine.Dimensions([20], null, Construction.Flat).Should().BeNull();
    }

    [Fact]
    public void UsedStitches_DictionaryOrderThenIncDec()
    {
        var p = Part(Construction.Round, 0, "6 aug3 db", "6 ms, (1 br) x2", "bad");
        PatternEngine.UsedStitches([p], Crochet).Select(s => (s.Abbr, s.Produces))
            .Should().Equal(("ms", 1), ("br", 1), ("aug3 db", 3));
    }

    [Fact]
    public void Stitches_SynthesizesIncDec()
    {
        Stitches.Find(Crochet, "aug3 db").Should().Be(new StitchDef("aug3 db", "Designer_Stitch_Inc", 1, 3, 1.5, new IncDec(true, 3, "db")));
        Stitches.Find(Crochet, "dim br")!.Consumes.Should().Be(2);
        Stitches.Find(Tricot, "aug ms").Should().BeNull();
        Stitches.Find(Crochet, "dim br")!.Name.Should().Be("Designer_Stitch_Dec: 2, br");
    }
}
