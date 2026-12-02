// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Presentation.Tests.TestSupport;
using Looma.Presentation.ViewModels.Sections.Patterns;
using Looma.Presentation.ViewModels.Sections.Projects;

namespace Looma.Presentation.Tests.Sections.Patterns;

public sealed class PatternFollowViewModelTests
{
    private readonly FakeNavigationService _nav = new();
    private readonly FakeProjectService _projects = new();
    private readonly FakeNotificationService _notifications = new();

    private static readonly DesignPart Head = new(Guid.NewGuid(), "Tête", Construction.Round, 0,
    [
        new DesignRow(Guid.NewGuid(), "6 ms"), new DesignRow(Guid.NewGuid(), "6 aug ms"),
        new DesignRow(Guid.NewGuid(), "(1 ms, aug ms) x6"), new DesignRow(Guid.NewGuid(), "(2 ms, aug ms) x6"),
        new DesignRow(Guid.NewGuid(), "24 ms", 4, "E", "Rembourrer"), new DesignRow(Guid.NewGuid(), "(2 ms, dim ms) x6"),
        new DesignRow(Guid.NewGuid(), "(1 ms, dim ms) x6"), new DesignRow(Guid.NewGuid(), "6 dim ms")
    ]);

    private static readonly DesignPart Ear = new(Guid.NewGuid(), "Oreille", Construction.Round, 0,
        [new DesignRow(Guid.NewGuid(), "6 ms"), new DesignRow(Guid.NewGuid(), "(1 ms, aug ms) x3")]);

    private static readonly DesignPart Empty = new(Guid.NewGuid(), "Vide", Construction.Flat, 10, []);

    private static Project BearProject(Dictionary<Guid, int>? progress = null, PatternDesign? design = null) => new()
    {
        ProjectId = 7, Name = "Doudou", Status = Status.InProgress, Note = null, BeginDate = null, EndDate = null,
        Pattern = new Pattern
        {
            Id = 4, Name = "Ourson", Type = PatternType.Crochet, IsPersonal = true, Url = null, Note = null,
            BeginDate = null, EndDate = null, Documents = [], Projects = [],
            Design = design ?? new PatternDesign { Parts = [Head, Empty, Ear] }
        },
        PatternProgress = progress ?? []
    };

    private PatternFollowViewModel Follow(Project project)
    {
        var vm = new PatternFollowViewModel(_nav, _projects, _notifications);
        vm.Load(project);
        return vm;
    }

    [Fact]
    public void Resumes_at_the_saved_row_with_the_current_row_highlighted()
    {
        var vm = Follow(BearProject(new() { [Head.Id] = 6 }));

        vm.Parts.Select(p => p.Name).Should().Equal("Tête", "Oreille"); // parties sans rang exclues
        vm.Title.Should().Be("Suivre · Ourson");
        vm.PositionText.Should().Be("Tête · rang 6 / 11");
        vm.CurrentText.Should().Be("24 ms (24 m.)");
        vm.Chart!.Slices.Should().Be(6);
        var current = vm.Rows.Single(r => r.IsCurrent);
        current.Text.Should().Be("Rg 5 à 8 (E) : 24 ms (24 m.)");
        current.Position.Should().Be("rang 6 (2/4)");
        current.Note.Should().Be("↳ Rembourrer");
        vm.StartLine.Should().Be("Cercle magique");
    }

    [Fact]
    public void Next_and_previous_move_one_row_and_save_the_progress()
    {
        var vm = Follow(BearProject());
        vm.Current.Should().Be(1);
        vm.PreviousCommand.CanExecute(null).Should().BeFalse();

        vm.NextCommand.Execute(null);
        vm.NextCommand.Execute(null);
        vm.PreviousCommand.Execute(null);

        vm.Current.Should().Be(2);
        _projects.ProgressUpdates.Should().Equal((7, Head.Id, 2), (7, Head.Id, 3), (7, Head.Id, 2));

        vm.Rows[^1].SelectCommand.Execute(null);
        vm.Current.Should().Be(11);
        vm.NextCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void Each_part_keeps_its_own_progress_bounded_by_its_rows()
    {
        var vm = Follow(BearProject(new() { [Head.Id] = 4, [Ear.Id] = 40 }));

        vm.SelectedPart = vm.Parts[1];
        vm.Current.Should().Be(2); // l'oreille n'a que 2 rangs
        vm.PositionText.Should().Be("Oreille · rang 2 / 2");

        vm.SelectedPart = vm.Parts[0];
        vm.Current.Should().Be(4);
    }

    [Fact]
    public void A_design_without_rows_has_nothing_to_follow()
    {
        var vm = Follow(BearProject(design: new PatternDesign { Parts = [Empty] }));

        vm.HasParts.Should().BeFalse();
        vm.Rows.Should().BeEmpty();
    }

    [Fact]
    public void Project_detail_follows_a_designed_pattern_only()
    {
        var detail = new ProjectsDetailViewModel(_nav, _projects, _notifications, new FakeWoolStockService(),
            new FakeDocumentFilePicker(), new FakeRefreshService());

        detail.Load(BearProject());
        detail.CanFollowPattern.Should().BeTrue();
        detail.FollowPatternCommand.Execute(null);
        _nav.NavigatedTypes.Should().Contain(typeof(PatternFollowViewModel));

        detail.Load(BearProject(design: new PatternDesign { Parts = [Empty] }));
        detail.CanFollowPattern.Should().BeFalse();
    }
}
