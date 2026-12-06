// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Text.RegularExpressions;

namespace Looma.App.Tests.Views;

/// <summary>Caractérisation : un remaniement visuel garde toutes les liaisons (commandes et champs) des écrans.</summary>
public sealed partial class ViewBindingsTests
{
    [Theory]
    [InlineData("Views/Sections/Patterns/PatternDesignerView.axaml",
        "Abbr ActivateCommand AddPartCommand AddPhotosCommand AddRowCommand ApplyFixCommand Base Bases Blocks.Blocks " +
        "Blocks.IsUnreadable Blocks.Palette Blocks.RestartCommand Chart ChartNote Children ChooseTechniqueCommand " +
        "ColorOption ColorOptions Command Construction Constructions Count CountOption CountOptions DecrementCommand " +
        "DeleteCommand Description Designer.Technique Dimensions DrawAllCommand DrawNoneCommand DuplicateCommand " +
        "ErrorText ExportPdfCommand FixLabel FollowCommand GaugeRows GaugeStitches GaugeStitchesLabel GoBackCommand " +
        "HasError HasFix HelpStitches Hex IncrementCommand InsertBelowCommand IsActive IsChoosingTechnique IsCreating " +
        "IsDirty IsDrawn IsEditorVisible IsHelpVisible IsNoteVisible IsSelected IsSupported IsTextMode Label " +
        "MoveDownCommand MoveLeftCommand MoveRightCommand MoveUpCommand Name Note Parts Path PatternName Photos " +
        "RemoveCommand Rows SaveCommand SelectCommand ShowPalette StartCount StartCountLabel StartLine StatusText " +
        "Symbol Text Times Tip Title ToggleHelpCommand ToggleNoteCommand Tool UntilEnd WoolSuggestions Yarn")]
    [InlineData("Views/Sections/Patterns/PatternFollowView.axaml",
        "Chart Current CurrentText Dot GoBackCommand HasDot HasNote HasParts HasSeveralParts IsCurrent IsCurrentError IsError Name NextCommand Note Parts Photos Position PositionText PreviousCommand Rows SelectedPart StartLine Technique Text Title Total")]
    [InlineData("Views/Sections/Patterns/PatternsDetailView.axaml",
        "CanDesign CanFollow CanOpen ConfirmDeleteCommand DesignButtonText DetailInfos Document.Nickname Documents EditCommand ExportPdfCommand FollowCommand GoBackCommand HasDocuments HasProjects IsDesigned IsFileMissing Name Note OpenCommand OpenDesignerCommand Projects Projects.Count SaveNoteCommand SizeDisplay StatusDisplay TypeDisplay Url")]
    [InlineData("Views/Sections/Projects/ProjectsDetailView.axaml",
        "AddCommand AlreadyDeductedSummary AvailableSummary Brand CanFollowPattern Colors ConfirmDeleteCommand DeductWoolImmediately Display.HasImages Display.HasMultipleImages Display.HasWools Display.ImagePositionDisplay Display.IsInProgress Display.IsPaused Display.IsWishlist Display.Name Display.Note Display.PatternActionText Display.Pattern.Documents.Count Display.PatternName Display.PatternNoteDisplay Display.PatternTypeDisplay Display.Pattern.Url Display.ProjectInfos Display.SelectedImage.SourcePath Display.StatusDisplay Display.Wools EditCommand FinishProjectCommand FollowPatternCommand GoBackCommand Label Name NextImageCommand OpenPatternCommand PauseProjectCommand PreviousImageCommand ResumeProjectCommand SaveNoteCommand StartProjectCommand UsedSummary Value WoolAdjustmentMode WoolAdjustmentModes WoolAdjustmentQuantityText WoolDisplayMode WoolDisplayModes")]
    [InlineData("UserControls/PaginationControl.axaml",
        "HasNextPage HasPreviousPage NextPageCommand PageInfo PreviousPageCommand")]
    public void View_keeps_its_bindings(string view, string expected)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Looma.sln"))) root = root.Parent!;
        var xaml = File.ReadAllText(Path.Combine(root.FullName, "src", "Looma.Views", view));

        var paths = BindingPath().Matches(xaml).Select(m => m.Groups[1].Value).ToHashSet();

        paths.Should().BeEquivalentTo(expected.Split(' '));
    }

    // {Binding X}, {Binding !X}, {Binding X, …} : le chemin seul, sans négation ni source nommée
    [GeneratedRegex(@"\{Binding !*([A-Za-z][\w.]*)(?![\w.]*=)")]
    private static partial Regex BindingPath();
}
