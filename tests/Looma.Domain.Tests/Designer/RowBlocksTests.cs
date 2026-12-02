// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;

namespace Looma.Domain.Tests.Designer;

public class RowBlocksTests
{
    private static StitchItem Ms(int count = 1) => new("ms", count);

    private static RepeatItem Rep(IReadOnlyList<NotationItem> items, int? times = 2) => new(items, times);

    [Fact]
    public void InsertStitch_MergesWithIdenticalPrevious()
    {
        RowBlocks.InsertStitch([], [], "ms").Should().Equal(Ms());
        RowBlocks.InsertStitch([Ms(2)], [], "ms").Should().Equal(Ms(3));
        RowBlocks.InsertStitch([Ms()], [], "aug").Should().Equal(Ms(), new StitchItem("aug", 1));
    }

    [Fact]
    public void Insert_AtPosition()
    {
        var br = new StitchItem("br", 1);
        RowBlocks.InsertStitch([Ms(), br], [], "db", 1).Should().Equal(Ms(), new StitchItem("db", 1), br);
        RowBlocks.InsertStitch([Ms(), br], [], "ms", 1).Should().Equal(Ms(2), br);
        var (items, path) = RowBlocks.InsertItem([Ms(), br], [], Rep([]), 1);
        items.Should().Equal(Ms(), Rep([]), br);
        path.Should().Equal(1);
    }

    [Fact]
    public void InsertionPoint_InsideSelectedRepeat_AfterSelectedBlock_ElseAtEnd()
    {
        IReadOnlyList<NotationItem> items = [Ms(), Rep([Ms(), Ms()]), Ms()];
        Check(RowBlocks.InsertionPoint(items, []), [], 3);
        Check(RowBlocks.InsertionPoint(items, [1]), [1], 2);
        Check(RowBlocks.InsertionPoint(items, [0]), [], 1);
        Check(RowBlocks.InsertionPoint(items, [1, 0]), [1], 1);

        static void Check((IReadOnlyList<int> Container, int At) p, int[] container, int at)
        {
            p.Container.Should().Equal(container);
            p.At.Should().Be(at);
        }
    }

    [Fact]
    public void InsertIntoNestedRepeat() =>
        RowBlocks.InsertStitch([Ms(), Rep([])], [1], "aug").Should().Equal(Ms(), Rep([new StitchItem("aug", 1)]));

    [Fact]
    public void UpdateAndRemoveNested()
    {
        IReadOnlyList<NotationItem> items = [Rep([Ms(), Ms(3)])];
        RowBlocks.UpdateAt(items, [0, 1], it => ((StitchItem)it) with { Count = 5 }).Should().Equal(Rep([Ms(), Ms(5)]));
        RowBlocks.RemoveAt(items, [0, 0]).Should().Equal(Rep([Ms(3)]));
    }

    [Fact]
    public void Prune_RemovesEmptyRepeats() =>
        RowNotation.Format(RowBlocks.Prune([Ms(), Rep([Rep([])]), new NoteItem("x")])).Should().Be("1 ms, \"x\"");

    [Fact]
    public void SuggestFix_AdjustsRepeatCount() =>
        RowBlocks.SuggestFix([Rep([Ms(), new StitchItem("aug ms", 1)], 5)], PatternType.Crochet, 12)
            .Should().Equal(Rep([Ms(), new StitchItem("aug ms", 1)], 6));

    [Fact]
    public void SuggestFix_ElseAdjustsLastStitch() =>
        RowBlocks.SuggestFix([new StitchItem("end", 18)], PatternType.Tricot, 20).Should().Equal(new StitchItem("end", 20));

    [Fact]
    public void SuggestFix_NothingWhenImpossibleOrAlreadyRight()
    {
        RowBlocks.SuggestFix([Rep([Ms(5)], 2)], PatternType.Crochet, 12).Should().BeNull();
        RowBlocks.SuggestFix([Ms(12)], PatternType.Crochet, 12).Should().BeNull();
        RowBlocks.SuggestFix([Ms(3)], PatternType.Crochet, 0).Should().BeNull();
    }
}
