// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Domain.Request;
using Looma.Presentation.Tests.TestSupport;
using Looma.Presentation.ViewModels.Sections.Patterns;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Presentation.Tests.Sections.Patterns;

public sealed class RowBlocksViewModelTests
{
    private readonly FakeSettingsService _settings = new();

    private PatternDesignerViewModel Designer(string rowText, PatternType type = PatternType.Crochet, int start = 6)
    {
        var vm = new PatternDesignerViewModel(new FakeNavigationService(), new FakePatternService(), new FakeWoolService(),
            _settings, new FakeNotificationService(), new FakeDocumentService(), new FakeDocumentFilePicker(), new FakePatternPdfExporter(), new FakeProjectService());
        vm.Load(new Pattern
        {
            Id = 1, Name = "P", Type = type, IsPersonal = true, Url = null, Note = null, BeginDate = null, EndDate = null,
            Documents = [], Projects = [],
            Design = new PatternDesign
            {
                Parts = [new DesignPart(Guid.NewGuid(), "Tête", Construction.Round, start, [new DesignRow(Guid.NewGuid(), rowText)])]
            }
        });
        return vm;
    }

    private static DesignRowViewModel Row(PatternDesignerViewModel vm) => vm.Parts[0].Rows[0];

    private static void Click(RowBlocksViewModel blocks, string label) =>
        blocks.Palette.Single(p => p.Label == label).Command.Execute(null);

    [Fact]
    public void Blocks_read_the_row_text()
    {
        var row = Row(Designer("6 ms, (1 ms, aug3 db) x6, \"marqueur\""));
        var blocks = row.Blocks.Blocks;

        blocks.Should().HaveCount(3);
        blocks[0].Should().BeOfType<StitchBlockViewModel>().Which.Count.Should().Be(6);
        var repeat = blocks[1].Should().BeOfType<RepeatBlockViewModel>().Subject;
        repeat.Times.Should().Be(6);
        var inc = repeat.Children[1].Should().BeOfType<IncDecBlockViewModel>().Subject;
        (inc.Base, inc.CountOption.N, inc.CountOption.Label).Should().Be(("db", 3, "3 dans 1"));
        blocks[2].Should().BeOfType<NoteBlockViewModel>().Which.Text.Should().Be("marqueur");
    }

    [Fact]
    public void Palette_appends_merges_and_inserts_after_the_selection()
    {
        var vm = Designer(string.Empty, start: 0);
        var row = Row(vm);

        row.Blocks.InsertStitch("ms");
        row.Blocks.InsertStitch("ms");
        row.Text.Should().Be("2 ms");
        row.IsActive.Should().BeTrue();
        row.ShowPalette.Should().BeTrue();

        Click(row.Blocks, "⋎ augmentation");
        row.Text.Should().Be("2 ms, 1 aug ms");

        row.Blocks.Blocks[0].SelectCommand.Execute(null);
        row.Blocks.InsertStitch("br");
        row.Text.Should().Be("2 ms, 1 br, 1 aug ms");

        Click(row.Blocks, "↩ fin du rang");
        Click(row.Blocks, "✎ texte");
        row.Text.Should().Be("2 ms, 1 br, 1 aug ms, \"\"");
        ((NoteBlockViewModel)row.Blocks.Blocks[3]).Text = "fin « ici »";
        row.Text.Should().Be("2 ms, 1 br, 1 aug ms, \"fin  ici \"");
    }

    [Fact]
    public void Repeat_collects_inserted_blocks_and_is_only_written_once_not_empty()
    {
        var row = Row(Designer("6 ms"));

        Click(row.Blocks, "↩ fin du rang");
        Click(row.Blocks, "↻ répétition");
        row.Text.Should().Be("6 ms", "an empty repeat has no text form");

        row.Blocks.InsertStitch("ms");
        Click(row.Blocks, "⋎ augmentation");
        row.Text.Should().Be("6 ms, (1 ms, 1 aug ms) x2");

        var repeat = (RepeatBlockViewModel)row.Blocks.Blocks[1];
        repeat.UntilEnd = true;
        row.Text.Should().Be("6 ms, (1 ms, 1 aug ms) xfin");
        repeat.UntilEnd = false;
        repeat.IncrementCommand.Execute(null);
        row.Text.Should().Be("6 ms, (1 ms, 1 aug ms) x3");
    }

    [Fact]
    public void The_smallest_selected_box_receives_the_next_blocks_and_the_row_box_goes_back_to_the_row()
    {
        var row = Row(Designer(string.Empty, start: 0));

        Click(row.Blocks, "↻ répétition");
        row.Blocks.InsertStitch("ms");
        row.Blocks.Blocks[0].SelectCommand.Execute(null);
        Click(row.Blocks, "↻ répétition");
        row.Blocks.InsertStitch("db");
        row.Text.Should().Be("(1 ms, (1 db) x2) x2", "a selected repeat takes a nested repeat");

        var inner = ((RepeatBlockViewModel)row.Blocks.Blocks[0]).Children[1];
        inner.SelectCommand.Execute(null);
        row.Blocks.InsertStitch("br");
        row.Text.Should().Be("(1 ms, (1 db, 1 br) x2) x2", "the inner repeat is the smallest selected box");

        row.Blocks.Blocks[0].SelectCommand.Execute(null);
        row.Blocks.InsertStitch("ml");
        row.Text.Should().Be("(1 ms, (1 db, 1 br) x2, 1 ml) x2", "the parent repeat: after the inner one");

        row.Blocks.SelectRowCommand.Execute(null);
        row.Blocks.Blocks.Should().AllSatisfy(b => b.IsSelected.Should().BeFalse());
        Click(row.Blocks, "↻ répétition");
        row.Blocks.InsertStitch("ml");
        row.Text.Should().Be("(1 ms, (1 db, 1 br) x2, 1 ml) x2, (1 ml) x2", "the row box: a second repeat chained after");
    }

    [Fact]
    public void Editing_a_value_keeps_the_blocks_but_recounts_the_row()
    {
        var row = Row(Designer("5 ms, aug ms"));
        var first = (StitchBlockViewModel)row.Blocks.Blocks[0];
        var inc = (IncDecBlockViewModel)row.Blocks.Blocks[1];

        first.Count = 4;
        row.Blocks.Blocks[0].Should().BeSameAs(first, "the focused input must survive");
        row.Text.Should().Be("4 ms, 1 aug ms");
        row.ErrorText.Should().Contain("5 m.");

        inc.CountOption = inc.CountOptions.Single(o => o.N == 3);
        inc.Base = "db";
        row.Text.Should().Be("4 ms, 1 aug3 db");

        first.DecrementCommand.Execute(null);
        first.DecrementCommand.Execute(null);
        first.DecrementCommand.Execute(null);
        first.DecrementCommand.Execute(null);
        first.Count.Should().Be(1);

        row.Blocks.Blocks[1].RemoveCommand.Execute(null);
        row.Text.Should().Be("1 ms");
    }

    [Fact]
    public void Text_changed_elsewhere_is_reread_and_unreadable_text_can_be_restarted()
    {
        var row = Row(Designer("5 ms"));

        row.ApplyFixCommand.Execute(null);
        ((StitchBlockViewModel)row.Blocks.Blocks.Single()).Count.Should().Be(6);

        row.Text = "*1 ms* 6 fois";
        row.Blocks.IsUnreadable.Should().BeTrue();
        row.Blocks.Blocks.Should().BeEmpty();

        row.Blocks.RestartCommand.Execute(null);
        row.Text.Should().BeEmpty();
        row.Blocks.IsUnreadable.Should().BeFalse();
    }

    [Fact]
    public void Knitting_palette_has_no_crochet_increase_and_only_one_row_is_active()
    {
        var vm = Designer("6 end", PatternType.Tricot);
        vm.Parts[0].Rows[0].InsertBelowCommand.Execute(null);
        var (a, b) = (vm.Parts[0].Rows[0], vm.Parts[0].Rows[1]);

        a.Blocks.Palette.Select(p => p.Label).Should().Contain("aug").And.NotContain("⋎ augmentation");
        a.ActivateCommand.Execute(null);
        b.ActivateCommand.Execute(null);
        (a.IsActive, b.IsActive).Should().Be((false, true));
    }

    [Fact]
    public void Text_mode_is_restored_and_remembered()
    {
        _settings.DesignerTextMode = true;
        var vm = Designer("6 ms");
        Row(vm).IsTextMode.Should().BeFalse();

        vm.OnNavigatedTo();
        Row(vm).IsTextMode.Should().BeTrue();
        Row(vm).ShowPalette.Should().BeFalse();

        vm.IsTextMode = false;
        _settings.DesignerTextMode.Should().BeFalse();
    }

    [Fact]
    public async Task Create_my_pattern_opens_the_designer_which_creates_the_pattern_on_first_save()
    {
        var nav = new FakeNavigationService();
        var patterns = new FakePatternService { AddResult = ResultT<Pattern>.Ok(TestData.Pattern(id: 12, name: "Doudou", type: PatternType.Tricot)) };
        nav.ViewModelFactory = t => t == typeof(PatternDesignerViewModel)
            ? new PatternDesignerViewModel(nav, patterns, new FakeWoolService(), _settings, new FakeNotificationService(), new FakeDocumentService(), new FakeDocumentFilePicker(), new FakePatternPdfExporter(), new FakeProjectService())
            : null!;
        new PatternsListViewModel(nav, patterns, new FakeProjectService(), new FakeNotificationService(), new FakeRefreshService())
            .CreateDesignCommand.Execute(null);

        var vm = nav.CurrentPage.Should().BeOfType<PatternDesignerViewModel>().Subject;
        vm.Title.Should().Be("Créer mon patron");
        (vm.IsCreating, vm.IsChoosingTechnique, vm.IsEditorVisible).Should().Be((true, true, false));

        vm.ChooseTechniqueCommand.Execute(PatternType.Tricot);
        vm.IsEditorVisible.Should().BeTrue();
        vm.Parts.Single().StartLine.Should().Be("Monter 20 m.");
        vm.Parts[0].Rows.Should().BeEmpty();
        vm.Parts[0].AddRowCommand.Execute(null);
        vm.Parts[0].Rows[0].Blocks.Palette.Select(p => p.Label).Should().Contain("end");

        vm.PatternName = "Doudou";
        await vm.SaveCommand.ExecuteAsync(null);

        patterns.AddRequests.Single().Should().Be(new CreatePatternRequest("Doudou", null, null, PatternType.Tricot, true));
        patterns.DesignUpdates.Single().PatternId.Should().Be(12);
        (vm.IsCreating, vm.Title).Should().Be((false, "Conception · Doudou"));

        await vm.SaveCommand.ExecuteAsync(null);
        patterns.AddRequests.Should().HaveCount(1, "the pattern is created only once");
    }

    [Fact]
    public async Task Leaving_while_choosing_the_technique_creates_nothing()
    {
        var nav = new FakeNavigationService();
        var patterns = new FakePatternService();
        var vm = new PatternDesignerViewModel(nav, patterns, new FakeWoolService(), _settings, new FakeNotificationService(), new FakeDocumentService(), new FakeDocumentFilePicker(), new FakePatternPdfExporter(), new FakeProjectService());
        vm.InitCreate();

        await vm.GoBackCommand.ExecuteAsync(null);

        patterns.AddRequests.Should().BeEmpty();
        nav.GoBackCount.Should().Be(1);
    }
}
