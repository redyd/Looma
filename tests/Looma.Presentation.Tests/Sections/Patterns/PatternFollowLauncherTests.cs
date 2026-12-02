// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Presentation.Notifications;
using Looma.Presentation.Tests.TestSupport;
using Looma.Presentation.ViewModels.Sections.Patterns;
using Looma.Presentation.ViewModels.Sections.Projects;
using Looma.Presentation.ViewModels.Shared.Documents;
using Looma.Domain.Search;

namespace Looma.Presentation.Tests.Sections.Patterns;

/// <summary>Section Patrons : badge, suivi depuis la liste / le détail / le designer, PDF depuis le détail.</summary>
public sealed class PatternFollowLauncherTests
{
    private readonly FakeNavigationService _nav = new();
    private readonly FakeProjectService _projects = new();
    private readonly FakePatternService _patterns = new();
    private readonly FakeNotificationService _notifications = new();

    private static readonly PatternDesign Design = new()
    {
        Yarn = "Coton", Tool = "Crochet 3 mm", Gauge = new Gauge(20, 22),
        Parts = [new DesignPart(Guid.NewGuid(), "Tête", Construction.Round, 0, [new DesignRow(Guid.NewGuid(), "6 ms")])]
    };

    private static Pattern Bear(PatternDesign? design = null, params PatternProject[] projects) => new()
    {
        Id = 4, Name = "Ourson", Type = PatternType.Crochet, IsPersonal = true, Url = null, Note = null,
        BeginDate = null, EndDate = null, Documents = [], Projects = projects, Design = design ?? Design
    };

    private static PatternProject P(int id, Status status) => new() { Id = id, Name = $"Projet {id}", Status = status };

    [Fact]
    public void Follows_the_latest_project_in_progress_then_paused()
    {
        PatternFollowLauncher.ProjectToFollow(Bear(null, P(1, Status.InProgress), P(3, Status.InProgress), P(5, Status.Paused)))!.Id.Should().Be(3);
        PatternFollowLauncher.ProjectToFollow(Bear(null, P(2, Status.Finished), P(5, Status.Paused)))!.Id.Should().Be(5);
        PatternFollowLauncher.ProjectToFollow(Bear(null, P(2, Status.Finished), P(6, Status.Wishlist))).Should().BeNull();
        PatternFollowLauncher.CanFollow(Bear(new PatternDesign())).Should().BeFalse();
    }

    [Fact]
    public async Task Opens_the_follow_screen_of_that_project()
    {
        var project = TestData.Project(id: 3, pattern: Bear());
        _projects.ByIdResults[3] = ResultT<Project>.Ok(project);
        _nav.ViewModelFactory = t => t == typeof(PatternFollowViewModel) ? new PatternFollowViewModel(_nav, _projects, _notifications) : null!;

        await PatternFollowLauncher.FollowAsync(Bear(null, P(3, Status.InProgress)), _nav, _projects, _notifications);

        _nav.CurrentPage.Should().BeOfType<PatternFollowViewModel>().Which.PositionText.Should().Be("Tête · rang 1 / 1");
    }

    [Fact]
    public async Task Without_a_project_proposes_to_create_one_for_the_pattern()
    {
        var documents = new FakeDocumentService();
        _nav.ViewModelFactory = t => t == typeof(ProjectsFormViewModel)
            ? new ProjectsFormViewModel(_nav, _projects, _patterns, new FakeWoolService(), documents, _notifications,
                new PatternSearchSpec(), new WoolSearchSpec(), new DocumentsPickerFormViewModel(documents, new FakeDocumentFilePicker(), _notifications))
            : null!;

        await PatternFollowLauncher.FollowAsync(Bear(), _nav, _projects, _notifications);

        var form = _nav.CurrentPage.Should().BeOfType<ProjectsFormViewModel>().Subject;
        form.SelectedPattern!.Id.Should().Be(4);
        form.Name.Should().Be("Ourson");
        _notifications.Calls.Should().Contain(c => c.Severity == NotificationSeverity.Info);
    }

    [Fact]
    public async Task Detail_shows_material_follows_and_exports()
    {
        var pdf = new FakePatternPdfExporter();
        var detail = new PatternsDetailViewModel(_nav, _patterns, _projects, new FakeDocumentService(), _notifications,
            new FakeRefreshService(), pdf);
        detail.Load(Bear());

        detail.IsDesigned.Should().BeTrue();
        detail.CanFollow.Should().BeTrue();
        detail.DetailInfos.Select(i => (i.Label, i.Value)).Should().Contain([("Laine", "Coton"), ("Crochet", "Crochet 3 mm"),
            ("Échantillon", "20 ms × 22 rangs = 10 × 10 cm")]);

        await detail.ExportPdfCommand.ExecuteAsync(null);
        pdf.Exported.Single().Title.Should().Be("Ourson");

        detail.Load(Bear(new PatternDesign()));
        detail.CanFollow.Should().BeFalse();
    }

    [Fact]
    public void List_cards_show_the_badge_and_follow_action()
    {
        var list = new PatternsListViewModel(_nav, _patterns, _projects, _notifications, new FakeRefreshService());
        _patterns.GetAllResult = ResultT<IReadOnlyList<Pattern>>.Ok([Bear(), TestData.Pattern(id: 9)]);

        list.OnNavigatedTo();

        list.CurrentPageEntities.Select(i => (i.IsDesigned, i.CanFollow)).Should().Equal((true, true), (false, false));
    }

    [Fact]
    public async Task Designer_saves_then_follows()
    {
        _patterns.ByIdResults[4] = ResultT<Pattern>.Ok(Bear(null, P(3, Status.InProgress)));
        _projects.ByIdResults[3] = ResultT<Project>.Ok(TestData.Project(id: 3, pattern: Bear()));
        var designer = new PatternDesignerViewModel(_nav, _patterns, new FakeWoolService(), new FakeSettingsService(), _notifications,
            new FakeDocumentService(), new FakeDocumentFilePicker(), new FakePatternPdfExporter(), _projects);
        designer.Load(Bear());
        designer.Parts[0].Name = "Tête ronde";

        await designer.FollowCommand.ExecuteAsync(null);

        _patterns.DesignUpdates.Should().ContainSingle();
        _nav.NavigatedTypes.Should().Contain(typeof(PatternFollowViewModel));
    }
}
