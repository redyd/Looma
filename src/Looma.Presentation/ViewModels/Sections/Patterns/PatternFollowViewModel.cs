// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Domain.IServices;
using Looma.Presentation.Navigation;
using Looma.Presentation.Notifications;
using Looma.Presentation.ViewModels.Base;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Presentation.ViewModels.Sections.Patterns;

/// <summary>Une ligne de la liste des rangs ; <see cref="Position"/> = « rang 6 (2/4) » sur la ligne courante d'un rang répété.</summary>
public sealed partial class FollowRowViewModel(int first, int last, string text, string? note, string? dot, bool isError, Action<int> goTo)
    : ObservableObject
{
    public int First { get; } = first;
    public int Last { get; } = last;
    public string Text { get; } = text;
    public string? Note { get; } = note;
    public bool HasNote => Note is not null;
    public string? Dot { get; } = dot;
    public bool HasDot => Dot is not null;
    public bool IsError { get; } = isError;

    [ObservableProperty] public partial bool IsCurrent { get; set; }
    [ObservableProperty] public partial string? Position { get; set; }

    [RelayCommand]
    private void Select() => goTo(First);
}

/// <summary>Suivre un patron conçu rang par rang depuis un projet ; la progression est mémorisée par partie.</summary>
public partial class PatternFollowViewModel(
    INavigationService nav,
    IProjectService projectService,
    INotificationService notifications) : PageViewModelBase
{
    private int _projectId;
    private readonly Dictionary<Guid, int> _progress = [];
    private readonly Dictionary<Guid, string> _imagePaths = [];
    private ComputedPart? _computed;

    public PatternType Technique { get; private set; }

    public IReadOnlyList<DesignPart> Parts { get; private set; } = [];

    public bool HasParts => Parts.Count > 0;
    public bool HasSeveralParts => Parts.Count > 1;

    [ObservableProperty] public partial DesignPart? SelectedPart { get; set; }
    [ObservableProperty] public partial int Current { get; set; }
    [ObservableProperty] public partial int Total { get; set; }
    [ObservableProperty] public partial ChartModel? Chart { get; set; }
    [ObservableProperty] public partial string StartLine { get; set; } = string.Empty;
    [ObservableProperty] public partial IReadOnlyList<FollowRowViewModel> Rows { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<string> Photos { get; set; } = [];
    [ObservableProperty] public partial FollowRowViewModel? CurrentRow { get; set; }

    /// <summary>« Tête · rang 6 / 11 ».</summary>
    public string PositionText => SelectedPart is null ? string.Empty : Translation.Format("Follow_Position", SelectedPart.Name, Current, Total);

    /// <summary>Texte du rang courant en grand : « 24 ms (24 m.) ».</summary>
    public string CurrentText => _computed?.Rows.FirstOrDefault(r => Current >= r.First && Current <= r.Last) is { } row
        ? $"{row.Written} {Translation.Format("Designer_Sheet_Count", _computed.Counts[Current])}"
        : string.Empty;

    public bool IsCurrentError => CurrentRow?.IsError ?? false;

    public void Load(Project project)
    {
        _projectId = project.ProjectId;
        Technique = project.Pattern?.Type ?? PatternType.Crochet;
        Title = Translation.Format("Follow_Title", project.Pattern?.Name ?? project.Name);
        foreach (var (part, row) in project.PatternProgress) _progress[part] = row;
        foreach (var doc in project.Pattern?.Documents ?? [])
            if (doc.StoragePath is { } path) _imagePaths[doc.Id] = path;
        Parts = project.Pattern?.Design?.Parts.Where(p => p.Rows.Count > 0).ToList() ?? [];
        OnPropertyChanged(nameof(Parts));
        OnPropertyChanged(nameof(HasParts));
        OnPropertyChanged(nameof(HasSeveralParts));
        SelectedPart = Parts.FirstOrDefault();
    }

    partial void OnSelectedPartChanged(DesignPart? value)
    {
        if (value is null) return;
        _computed = PatternEngine.ComputePart(value, Technique);
        Chart = ChartLayout.Build(value, Technique);
        StartLine = PatternSheetBuilder.StartLine(value, Technique);
        Photos = (value.ImageIds ?? []).Where(_imagePaths.ContainsKey).Select(id => _imagePaths[id]).ToList();
        Rows = _computed.Rows.Select((r, i) =>
        {
            var row = value.Rows[i];
            var dot = YarnColors.All.FirstOrDefault(c => c.Id == row.Color).Hex;
            var label = r.IsRepeated ? Translation.Format("Designer_Row_LabelRange", r.First, r.Last) : Translation.Format("Designer_Row_Label", r.First);
            if (dot is not null) label += $" ({row.Color})";
            var text = $"{label} : {r.Written} {Translation.Format("Designer_Sheet_Count", r.Count)}{(r.Error is null ? "" : " ⚠")}";
            return new FollowRowViewModel(r.First, r.Last, text, string.IsNullOrWhiteSpace(row.Note) ? null : $"↳ {row.Note.Trim()}",
                dot, r.Error is not null, GoTo);
        }).ToList();
        Total = _computed.Layout.Count;
        // reprise au rang mémorisé (borné si la partie a été raccourcie depuis)
        ApplyCurrent(Math.Clamp(_progress.GetValueOrDefault(value.Id, 1), 1, Math.Max(1, Total)));
    }

    private void ApplyCurrent(int row)
    {
        Current = row;
        foreach (var r in Rows)
        {
            r.IsCurrent = row >= r.First && row <= r.Last;
            r.Position = r.IsCurrent && r.Last > r.First ? Translation.Format("Follow_RepeatPosition", row, row - r.First + 1, r.Last - r.First + 1) : null;
        }
        CurrentRow = Rows.FirstOrDefault(r => r.IsCurrent);
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(CurrentText));
        OnPropertyChanged(nameof(IsCurrentError));
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Va au rang <paramref name="row"/> de la partie affichée et mémorise la progression.</summary>
    public void GoTo(int row)
    {
        if (SelectedPart is not { } part || row < 1 || row > Total || row == Current) return;
        ApplyCurrent(row);
        _progress[part.Id] = row;
        _ = SaveAsync(part.Id, row);
    }

    private async Task SaveAsync(Guid partId, int row)
    {
        var result = await projectService.UpdatePatternProgressAsync(_projectId, partId, row);
        if (result.Failed) notifications.Error(result.Error ?? Translation["Follow_Notifications_UnableToSave"]);
    }

    private bool CanGoPrevious() => Current > 1;
    private bool CanGoNext() => Current < Total;

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void Previous() => GoTo(Current - 1);

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => GoTo(Current + 1);

    [RelayCommand]
    private void GoBack() => nav.GoBack();
}
