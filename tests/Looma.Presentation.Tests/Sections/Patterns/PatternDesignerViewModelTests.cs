// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Presentation.Notifications;
using Looma.Presentation.Tests.TestSupport;
using Looma.Presentation.ViewModels.Sections.Patterns;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Presentation.Tests.Sections.Patterns;

public sealed class PatternDesignerViewModelTests
{
    private readonly FakeNavigationService _nav = new();
    private readonly FakePatternService _patterns = new();
    private readonly FakeWoolService _wools = new();
    private readonly FakeNotificationService _notifications = new();
    private readonly FakeSettingsService _settings = new();
    private readonly FakeDocumentService _documents = new();
    private readonly FakeDocumentFilePicker _photoPicker = new();
    private readonly FakePatternPdfExporter _pdf = new();
    private readonly FakeProjectService _projects = new();

    private PatternDesignerViewModel Create(Pattern pattern)
    {
        var vm = new PatternDesignerViewModel(_nav, _patterns, _wools, _settings, _notifications, _documents, _photoPicker, _pdf, _projects);
        vm.Load(pattern);
        return vm;
    }

    private static Pattern WithDesign(PatternDesign? design, PatternType type = PatternType.Crochet) =>
        new()
        {
            Id = 4, Name = "Ourson", Type = type, IsPersonal = true, Url = null, Note = null,
            BeginDate = null, EndDate = null, Documents = [], Projects = [], Design = design
        };

    private static PatternDesign Bear() => new()
    {
        Tool = "Crochet 3 mm",
        Parts =
        [
            new DesignPart(Guid.NewGuid(), "Tête", Construction.Round, 0,
            [
                new DesignRow(Guid.NewGuid(), "6 ms"),
                new DesignRow(Guid.NewGuid(), "6 aug ms"),
                new DesignRow(Guid.NewGuid(), "18 ms", 2, "B", "Rembourrer")
            ])
        ]
    };

    [Fact]
    public void New_design_starts_with_one_empty_part_and_is_dirty()
    {
        var vm = Create(WithDesign(null, PatternType.Tricot));

        vm.Title.Should().Be("Conception · Ourson");
        vm.Parts.Should().ContainSingle(p => p.Name == "Partie 1" && p.StartCount == 20 && p.Rows.Count == 0);
        vm.Parts[0].StartLine.Should().Be("Monter 20 m.");
        vm.IsDirty.Should().BeTrue();
    }

    [Fact]
    public void Loading_an_existing_design_computes_labels_counts_and_errors()
    {
        var vm = Create(WithDesign(Bear()));
        var head = vm.Parts.Single();

        vm.IsDirty.Should().BeFalse();
        head.StartLine.Should().Be("Cercle magique");
        head.Rows.Select(r => r.Label).Should().Equal("Rg 1", "Rg 2", "Rg 3 à 4");
        head.Rows[1].StatusText.Should().Be("✓ 6 → 12 mailles");
        head.Rows[2].ErrorText.Should().Be("Ce rang utilise 18 m. alors qu'il y en a 12 (rang 3)");
        head.Rows[2].FixText.Should().Be("12 ms");
        head.Rows[2].ColorOption.Id.Should().Be("B");
        head.Rows[2].IsNoteVisible.Should().BeTrue();
        head.Dimensions.Should().Be("18 m. max · 4 rangs");
    }

    [Fact]
    public void Each_part_has_its_chart_and_drawn_parts_are_saved()
    {
        var design = Bear();
        var ear = new DesignPart(Guid.NewGuid(), "Oreille", Construction.Round, 0, [new DesignRow(Guid.NewGuid(), "6 ms")]);
        var vm = Create(WithDesign(design with { Parts = [.. design.Parts, ear], SchematicPartIds = [ear.Id] }));

        vm.Parts.Select(p => p.IsDrawn).Should().Equal(false, true);
        vm.Parts[0].Chart!.Mode.Should().Be(ChartMode.Round);
        vm.Parts[0].ChartNote.Should().Be("Vue du dessus, rang par rang depuis le centre.");

        vm.DrawAllCommand.Execute(null);
        vm.IsDirty.Should().BeTrue();
        vm.BuildDesign().SchematicPartIds.Should().BeNull(); // toutes

        vm.DrawNoneCommand.Execute(null);
        vm.BuildDesign().SchematicPartIds.Should().BeEmpty();

        vm.Parts[1].IsDrawn = true;
        vm.BuildDesign().SchematicPartIds.Should().Equal(ear.Id);
    }

    [Fact]
    public void Sheet_preview_follows_every_edit()
    {
        var vm = Create(WithDesign(Bear()));
        vm.Sheet!.Blocks.OfType<SheetHeading>().Select(h => h.Text).Should().Contain("Tête");

        vm.Parts[0].Name = "Corps";

        vm.Sheet!.Blocks.OfType<SheetHeading>().Select(h => h.Text).Should().Contain("Corps").And.NotContain("Tête");
    }

    [Fact]
    public async Task Photos_become_pattern_documents_can_be_reordered_and_removing_one_keeps_the_document()
    {
        var cover = TestData.Document(nickname: "cover", storagePath: "/data/cover.jpg", patternId: 4);
        var detail = TestData.Document(nickname: "detail", storagePath: "/data/detail.jpg", patternId: 4);
        _photoPicker.NextPicks = ["/home/me/cover.jpg", "/home/me/detail.jpg"];
        _documents.AddAllResult = ResultT<IReadOnlyList<Document>>.Ok([cover, detail]);
        var vm = Create(WithDesign(Bear()));

        await vm.AddPhotosCommand.ExecuteAsync(null);

        _documents.AddAllRequests.Single().Should().OnlyContain(r => r.PatternId == 4);
        vm.Photos.Select(p => p.Path).Should().Equal("/data/cover.jpg", "/data/detail.jpg");
        vm.Sheet!.Blocks.OfType<SheetImages>().First().Should().Match<SheetImages>(i => i.Cover && i.Paths[0] == "/data/cover.jpg");

        vm.Photos[0].MoveLeftCommand.CanExecute(null).Should().BeFalse();
        vm.Photos[1].MoveRightCommand.CanExecute(null).Should().BeFalse();
        vm.Photos[1].MoveLeftCommand.Execute(null);

        vm.BuildDesign().ImageIds.Should().Equal(detail.Id, cover.Id);
        vm.Sheet!.Blocks.OfType<SheetImages>().First().Paths[0].Should().Be("/data/detail.jpg");
        vm.Photos[0].MoveLeftCommand.CanExecute(null).Should().BeFalse();
        vm.Photos[0].MoveRightCommand.CanExecute(null).Should().BeTrue();

        vm.Photos[1].RemoveCommand.Execute(null);

        vm.BuildDesign().ImageIds.Should().Equal(detail.Id);
        _documents.DeleteIds.Should().BeEmpty();
        vm.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task Part_photos_are_saved_with_the_part()
    {
        var photo = TestData.Document(storagePath: "/data/ear.jpg", patternId: 4);
        _photoPicker.NextPicks = ["/home/me/ear.jpg"];
        _documents.AddAllResult = ResultT<IReadOnlyList<Document>>.Ok([photo]);
        var vm = Create(WithDesign(Bear()));

        await vm.Parts[0].AddPhotosCommand.ExecuteAsync(null);

        vm.BuildDesign().Parts[0].ImageIds.Should().Equal(photo.Id);
    }

    [Fact]
    public async Task Export_sends_the_sheet_and_reports_the_file()
    {
        var vm = Create(WithDesign(Bear()));

        await vm.ExportPdfCommand.ExecuteAsync(null);

        _pdf.Exported.Single().Title.Should().Be("Ourson");
        _notifications.Calls.Should().Contain(c => c.Severity == NotificationSeverity.Success && c.Message.Contains("/tmp/patron.pdf"));

        _pdf.Result = ResultT<string?>.Failure("disque plein");
        await vm.ExportPdfCommand.ExecuteAsync(null);
        _notifications.Calls.Should().Contain(c => c.Severity == NotificationSeverity.Error && c.Message == "disque plein");
    }

    [Fact]
    public void Editing_a_row_recounts_and_the_fix_can_be_applied()
    {
        var vm = Create(WithDesign(Bear()));
        var row = vm.Parts[0].Rows[2];

        row.ApplyFixCommand.Execute(null);

        row.Text.Should().Be("12 ms");
        row.HasError.Should().BeFalse();
        row.StatusText.Should().Be("✓ 12 → 12 mailles");
        vm.IsDirty.Should().BeTrue();

        vm.Parts[0].Rows[0].Text = "foo";
        vm.Parts[0].Rows[0].ErrorText.Should().StartWith("Point inconnu");
    }

    [Fact]
    public void Row_tools_move_insert_duplicate_and_delete()
    {
        var vm = Create(WithDesign(Bear()));
        var rows = vm.Parts[0].Rows;
        var first = rows[0];

        first.MoveDownCommand.Execute(null);
        rows[1].Should().BeSameAs(first);
        rows[0].Label.Should().Be("Rg 1");
        first.MoveUpCommand.Execute(null);
        first.MoveUpCommand.Execute(null); // déjà en haut : sans effet
        rows[0].Should().BeSameAs(first);

        first.DuplicateCommand.Execute(null);
        rows[1].Text.Should().Be("6 ms");
        rows[1].Id.Should().NotBe(first.Id);

        first.InsertBelowCommand.Execute(null);
        rows[1].Text.Should().BeEmpty();
        rows[1].ErrorText.Should().Be("Rang vide");

        rows[1].DeleteCommand.Execute(null);
        rows.Should().HaveCount(4);
    }

    [Fact]
    public void Gauge_turns_counts_into_dimensions()
    {
        var vm = Create(WithDesign(Bear()));
        vm.Parts[0].Rows[2].ApplyFixCommand.Execute(null);

        vm.GaugeStitches = 20;
        vm.GaugeRows = 20;

        vm.Parts[0].Dimensions.Should().Be("Diamètre max ≈ 1.9 cm · Hauteur ≈ 2.0 cm");
    }

    [Fact]
    public async Task Save_writes_the_design_with_stock_yarn_and_keeps_unedited_data()
    {
        var original = Bear() with { ImageIds = [Guid.NewGuid()], SchematicPartIds = [Guid.NewGuid()] };
        _wools.GetAllResult = ResultT<IReadOnlyList<Wool>>.Ok([TestData.Wool(id: 9, name: "Cotton 8", brand: "Drops")]);
        var vm = Create(WithDesign(original));
        vm.OnNavigatedTo();
        vm.WoolSuggestions.Should().Equal("Drops Cotton 8");

        vm.Yarn = "Drops Cotton 8";
        vm.GaugeStitches = 20; // échantillon incomplet : ignoré
        vm.Parts[0].Name = "  ";
        vm.AddPartCommand.Execute(null);
        await vm.SaveCommand.ExecuteAsync(null);

        var (id, design) = _patterns.DesignUpdates.Single();
        id.Should().Be(4);
        design!.Yarn.Should().Be("Drops Cotton 8");
        design.WoolId.Should().Be(9);
        design.Gauge.Should().BeNull();
        design.ImageIds.Should().Equal(original.ImageIds);
        design.SchematicPartIds.Should().Equal([design.Parts[1].Id], "the drawn part no longer exists, the added one is drawn by default");
        design.Parts.Select(p => p.Name).Should().Equal("Partie 1", "Partie 2");
        design.Parts[0].Rows.Should().Equal(original.Parts[0].Rows);
        design.IsValid().Should().BeTrue();
        vm.IsDirty.Should().BeFalse();
        _notifications.Calls.Should().Contain(c => c.Severity == NotificationSeverity.Success);
    }

    [Fact]
    public async Task Going_back_saves_first_and_stays_when_saving_fails()
    {
        var vm = Create(WithDesign(Bear()));
        vm.Description = "Petit ourson";
        _patterns.UpdateResult = ResultT<Pattern>.Failure("disque plein");

        await vm.GoBackCommand.ExecuteAsync(null);

        _nav.GoBackCount.Should().Be(0);
        vm.IsDirty.Should().BeTrue();
        _notifications.Calls.Should().Contain(c => c.Severity == NotificationSeverity.Error && c.Message == "disque plein");

        _patterns.UpdateResult = ResultT<Pattern>.Ok(TestData.Pattern());
        await vm.GoBackCommand.ExecuteAsync(null);
        _nav.GoBackCount.Should().Be(1);
    }

    [Fact]
    public async Task Tunisian_crochet_is_not_designable()
    {
        var vm = Create(WithDesign(null, PatternType.TunisianCrochet));

        vm.IsSupported.Should().BeFalse();
        await vm.GoBackCommand.ExecuteAsync(null);

        _patterns.DesignUpdates.Should().BeEmpty();
        _nav.GoBackCount.Should().Be(1);
    }

    [Fact]
    public void Detail_page_opens_the_designer_for_crochet_and_knitting_only()
    {
        _nav.ViewModelFactory = t => t == typeof(PatternDesignerViewModel)
            ? new PatternDesignerViewModel(_nav, _patterns, _wools, _settings, _notifications, _documents, _photoPicker, _pdf, _projects)
            : null!;
        var detail = new PatternsDetailViewModel(_nav, _patterns, new FakeProjectService(), new FakeDocumentService(),
            _notifications, new FakeRefreshService(), new FakePatternPdfExporter());

        detail.Load(WithDesign(null));
        detail.CanDesign.Should().BeTrue();
        detail.DesignButtonText.Should().Be("Concevoir le patron");
        detail.OpenDesignerCommand.Execute(null);
        _nav.CurrentPage.Should().BeOfType<PatternDesignerViewModel>().Which.PatternName.Should().Be("Ourson");

        detail.Load(WithDesign(Bear(), PatternType.TunisianCrochet));
        detail.CanDesign.Should().BeFalse();
        detail.DesignButtonText.Should().Be("Modifier la conception");
    }
}
