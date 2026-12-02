// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;

namespace Looma.Domain.Tests.Designer;

public class RowNotationTests
{
    private const PatternType Crochet = PatternType.Crochet;
    private const PatternType Tricot = PatternType.Tricot;

    private static StitchItem St(string abbr, int count = 1) => new(abbr, count);

    private static IReadOnlyList<NotationItem> Ok(string text, PatternType tech)
    {
        var r = RowNotation.Parse(text, tech);
        r.Error.Should().BeNull(text);
        return r.Items!;
    }

    private static string ErrorKey(string text, PatternType tech) => RowNotation.Parse(text, tech).Error!.Key;

    [Fact]
    public void Parse_SimpleStitch() => Ok("6 ms", Crochet).Should().Equal(St("ms", 6));

    [Fact]
    public void Parse_Repeats()
    {
        Ok("(1 ms, 1 aug ms) x6", Crochet).Should().Equal(new RepeatItem([St("ms"), St("aug ms")], 6));
        Ok("(1 ms) × 6", Crochet).Should().Equal(new RepeatItem([St("ms")], 6));
        Ok("(2 end, 2 env) xfin", Tricot).Single().Should().BeOfType<RepeatItem>().Which.UntilEnd.Should().BeTrue();
        Ok("(1 end) x fin", Tricot).Single().Should().BeOfType<RepeatItem>().Which.UntilEnd.Should().BeTrue();
    }

    [Fact]
    public void Parse_IncDec_WordNumberAndBase()
    {
        Ok("aug ms", Crochet).Should().Equal(St("aug ms"));
        Ok("6 aug", Crochet).Should().Equal(St("aug ms", 6));
        Ok("aug3 db, dim br, 2 dim3 mc", Crochet).Should().Equal(St("aug3 db"), St("dim br"), St("dim3 mc", 2));
        Ok("aug2 br", Crochet).Should().Equal(St("aug br"));
        ErrorKey("aug1 ms", Crochet).Should().Be("Designer_Errors_IncDecRange");
        Ok("2 aug", Tricot).Should().Equal(St("aug", 2));
    }

    [Fact]
    public void Parse_Notes()
    {
        Ok("6 ms, \"changer de couleur\", 6 ms", Crochet).Should().Equal(St("ms", 6), new NoteItem("changer de couleur"), St("ms", 6));
        Ok("« placer un marqueur »", Crochet).Should().Equal(new NoteItem("placer un marqueur"));
        ErrorKey("6 ms, \"oups", Crochet).Should().Be("Designer_Errors_MissingQuote");
    }

    [Fact]
    public void Parse_ToleratesApproximateInput()
    {
        Ok("  6   MS ", Crochet).Should().Equal(St("ms", 6));
        Ok("3ms", Crochet).Should().Equal(St("ms", 3));
        Ok("2 jete", Tricot).Should().Equal(St("jeté", 2));
        Ok("2ens", Tricot).Should().Equal(St("2ens"));
        Ok("2 ecr", Crochet).Should().Equal(St("écr", 2));
    }

    [Theory]
    [InlineData("", "Designer_Errors_EmptyRow")]
    [InlineData("6 foo", "Designer_Errors_UnknownStitch")]
    [InlineData("(1 ms, 1 aug", "Designer_Errors_MissingParen")]
    [InlineData("(1 ms)", "Designer_Errors_MissingRepeatCount")]
    [InlineData("(1 ms) x0", "Designer_Errors_RepeatAtLeastOne")]
    [InlineData("0 ms", "Designer_Errors_StitchCountAtLeastOne")]
    [InlineData("6 end", "Designer_Errors_UnknownStitch")]
    [InlineData("*1 ms* 6 fois", "Designer_Errors_UnexpectedChar")]
    [InlineData("[3 br] dans la même maille", "Designer_Errors_UnexpectedChar")]
    [InlineData("6 dbr", "Designer_Errors_UnknownStitch")]
    [InlineData("6 ms 6 ms", "Designer_Errors_Unexpected")]
    [InlineData("6 ms,", "Designer_Errors_RowIncomplete")]
    public void Parse_ExplainsErrors(string text, string key) => ErrorKey(text, Crochet).Should().Be(key);

    [Fact]
    public void Format_RoundTripsAndDescribeIsReadable()
    {
        var k = Ok("(2 end, 2 env) xfin, \"marqueur\", ( 1 end ) x2", Tricot);
        RowNotation.Format(k).Should().Be("(2 end, 2 env) xfin, \"marqueur\", (1 end) x2");
        Ok(RowNotation.Format(k), Tricot).Should().Equal(k);
        // sans dictionnaire branché, Localizer renvoie la clé (+ arguments)
        RowNotation.Describe(k).Should().Be("*2 end, 2 env* Designer_Notation_UntilEnd, marqueur, *1 end* Designer_Notation_Times: 2");

        var c = Ok("(1 ms, aug3 db) x6, dim br", Crochet);
        RowNotation.Format(c).Should().Be("(1 ms, 1 aug3 db) x6, 1 dim br");
        Ok(RowNotation.Format(c), Crochet).Should().Equal(c);
    }
}
