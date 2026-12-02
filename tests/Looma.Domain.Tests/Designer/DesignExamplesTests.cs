// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;

namespace Looma.Domain.Tests.Designer;

/// <summary>Jeux d'exemple validés avec le client (spec « création de patron » §10).</summary>
public class DesignExamplesTests
{
    private static ComputedPart Compute(PatternType tech, int start, params (string Text, int Times)[] rows)
    {
        var c = PatternEngine.ComputePart(PatternEngineTests.Part(Construction.Round, start, rows), tech);
        c.ErrorRows.Should().BeEmpty();
        return c;
    }

    [Fact]
    public void Coaster() =>
        Compute(PatternType.Crochet, 0,
                ("12 br", 1), ("(1 mc, aug5 br) x6", 1), ("(1 ms, 5 ml, 5 saut) x6", 1), ("(1 ms, 2 saut, aug7 br, 2 saut) x6", 1),
                ("(3 ms, aug ms) x12", 1), ("(1 br, 1 ml, 1 saut) x30", 1), ("(2 ms, 1 picot) x30, \"arrêter le fil et rentrer les fils\"", 1))
            .Counts.Skip(1).Should().Equal(12, 36, 36, 48, 60, 60, 60);

    [Fact]
    public void RibbedHat() =>
        Compute(PatternType.Tricot, 96,
                ("(2 end, 2 env) xfin", 12), ("(1 end) xfin", 30), ("(6 end, 2ens) xfin", 1), ("(1 end) xfin", 1),
                ("(5 end, 2ens) xfin", 1), ("(1 end) xfin", 1), ("(4 end, 2ens) xfin", 1), ("(3 end, 2ens) xfin", 1),
                ("(2 end, 2ens) xfin", 1), ("(1 end, 2ens) xfin", 1), ("(2ens) xfin", 1))
            .Counts.Skip(43).Should().Equal(84, 84, 72, 72, 60, 48, 36, 24, 12);

    [Fact]
    public void BearHeadAndEar()
    {
        Compute(PatternType.Crochet, 0,
                ("6 ms", 1), ("6 aug ms", 1), ("(1 ms, aug ms) x6", 1), ("(2 ms, aug ms) x6", 1), ("24 ms", 4),
                ("(2 ms, dim ms) x6", 1), ("(1 ms, dim ms) x6", 1), ("6 dim ms", 1))
            .Counts.Skip(1).Should().Equal(6, 12, 18, 24, 24, 24, 24, 24, 18, 12, 6);

        Compute(PatternType.Crochet, 0, ("6 ms", 1), ("(1 ms, aug ms) x3", 1), ("9 ms", 2))
            .Counts.Skip(1).Should().Equal(6, 9, 9, 9);
    }
}
