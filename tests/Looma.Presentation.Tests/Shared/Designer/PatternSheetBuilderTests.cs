// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Presentation.Tests.Shared.Designer;

/// <summary>Contenu de la fiche patron (spec §7).</summary>
public sealed class PatternSheetBuilderTests
{
    private static readonly Guid Cover = Guid.NewGuid(), Other = Guid.NewGuid(), Missing = Guid.NewGuid(), EarPhoto = Guid.NewGuid();

    private static readonly DesignPart Head = new(Guid.NewGuid(), "Tête", Construction.Round, 0,
    [
        new DesignRow(Guid.NewGuid(), "6 ms"),
        new DesignRow(Guid.NewGuid(), "6 aug ms"),
        new DesignRow(Guid.NewGuid(), "(1 ms, aug ms) x6", 1, "A", "Bien serrer"),
        new DesignRow(Guid.NewGuid(), "20 ms", 2, "E")
    ]);

    private static readonly DesignPart Ear = new(Guid.NewGuid(), "Oreille", Construction.Round, 0,
        [new DesignRow(Guid.NewGuid(), "6 ms")], [EarPhoto]);

    private static SheetDocument Build(PatternDesign design) => PatternSheetBuilder.Build("Ourson", PatternType.Crochet, design,
        new Dictionary<Guid, string> { [Cover] = "/c.jpg", [Other] = "/o.jpg", [EarPhoto] = "/e.jpg" });

    private static string Text(SheetParagraph p) => string.Concat(p.Runs.Select(r => r.Text));

    [Fact]
    public void Sheet_follows_the_spec_order()
    {
        var doc = Build(new PatternDesign
        {
            Description = "Un ourson tout doux.", Yarn = "Coton", Tool = "Crochet 3 mm", Gauge = new Gauge(20, 12),
            Parts = [Head, Ear], SchematicPartIds = [Head.Id], ImageIds = [Cover, Missing, Other]
        });

        doc.Title.Should().Be("Ourson");
        doc.Watermark.Should().Be("Créé avec Looma");
        doc.Blocks[0].Should().Be(new SheetTitle("CROCHET", "Ourson"));
        doc.Blocks[1].Should().BeOfType<SheetImages>().Which.Should().Match<SheetImages>(i => i.Cover && i.Paths.Single() == "/c.jpg");
        Text((SheetParagraph)doc.Blocks[2]).Should().Be("Un ourson tout doux.");
        var texts = doc.Blocks.OfType<SheetParagraph>().Select(Text).ToList();
        texts.Should().Contain("Échantillon   20 ms × 12 rangs = 10 × 10 cm");
        texts.Should().Contain(t => t.StartsWith("Couleurs   A · Rose") && t.Contains("E · "));
        doc.Blocks.OfType<SheetLegend>().Single().Stitches.Select(s => s.Abbr).Should().Equal("ms", "aug ms");
        doc.Blocks.OfType<SheetHeading>().Select(h => h.Text).Should().Equal("Abréviations et symboles", "Tête", "Oreille", "Schéma");
        doc.Blocks.OfType<SheetChart>().Should().ContainSingle(c => c.Name == "Tête" && c.Model.Mode == ChartMode.Round);
        doc.Blocks.OfType<SheetImages>().Select(i => i.Paths).Should().BeEquivalentTo(new[] { new[] { "/c.jpg" }, ["/e.jpg"], ["/o.jpg"] },
            o => o.WithStrictOrdering());
    }

    [Fact]
    public void Rows_are_written_with_label_colour_count_note_and_error()
    {
        var lines = PatternSheetBuilder.Instructions(Head, PatternType.Crochet).ToList();

        lines.Select(Text).Should().Equal(
            "Cercle magique",
            "Rg 1 : 6 ms (6 m.)",
            "Rg 2 : 6 aug ms (12 m.)",
            "Rg 3 (A) : *1 ms, 1 aug ms* 6 fois (18 m.)",
            "↳ Bien serrer",
            "Rg 4 à 5 (E) : 20 ms (20 m.) ⚠");
        lines[3].Runs[0].Should().Match<SheetRun>(r => r.Bold && r.Dot == "#f472b6");
        lines[4].Indent.Should().BeGreaterThan(0);
        lines[5].Runs.Should().OnlyContain(r => r.Tone == SheetTone.Error);
    }
}
