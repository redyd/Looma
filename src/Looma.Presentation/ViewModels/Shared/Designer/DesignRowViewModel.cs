// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Base;

namespace Looma.Presentation.ViewModels.Shared.Designer;

/// <summary>Couleur de fil proposée pour un rang ; <see cref="Id"/> null = aucune.</summary>
public sealed record YarnColorOption(string? Id, string Name, string Hex);

/// <summary>Un rang en cours d'édition. Le statut (compte, erreur, correction) est recalculé par sa partie.</summary>
public partial class DesignRowViewModel : ViewModelBase
{
    private readonly DesignPartViewModel _part;

    public DesignRowViewModel(DesignPartViewModel part, DesignRow row)
    {
        _part = part;
        Id = row.Id;
        Text = row.Text;
        Times = row.Times;
        ColorOption = part.Designer.ColorOptions.FirstOrDefault(c => c.Id == row.Color) ?? part.Designer.ColorOptions[0];
        Note = row.Note;
        IsNoteVisible = !string.IsNullOrEmpty(row.Note);
        Blocks = new RowBlocksViewModel(this, part.Designer.Technique);
    }

    /// <summary>Saisie par blocs (mode simple) de ce rang.</summary>
    public RowBlocksViewModel Blocks { get; }

    public bool IsTextMode => _part.Designer.IsTextMode;

    public bool IsActive => _part.Designer.ActiveRow == this;

    internal void RaiseModeChanged()
    {
        OnPropertyChanged(nameof(IsTextMode));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(ShowPalette));
    }

    public bool ShowPalette => IsActive && !IsTextMode;

    /// <summary>Rend ce rang actif : c'est lui qui reçoit la palette de blocs.</summary>
    [RelayCommand]
    public void Activate() => _part.Designer.ActiveRow = this;

    public Guid Id { get; }

    public IReadOnlyList<YarnColorOption> ColorOptions => _part.Designer.ColorOptions;

    [ObservableProperty] public partial string Text { get; set; }
    [ObservableProperty] public partial int Times { get; set; }
    [ObservableProperty] public partial YarnColorOption ColorOption { get; set; }
    [ObservableProperty] public partial string? Note { get; set; }
    [ObservableProperty] public partial bool IsNoteVisible { get; set; }

    [ObservableProperty] public partial string Label { get; set; } = string.Empty;
    [ObservableProperty] public partial string? StatusText { get; set; }
    [ObservableProperty] public partial string? ErrorText { get; set; }
    [ObservableProperty] public partial string? FixText { get; set; }

    public bool HasColor => ColorOption.Id is not null;

    partial void OnTextChanged(string value)
    {
        _part.RowChanged();
        if (Blocks is { IsSyncing: false }) Blocks.Reload(); // texte saisi, corrigé ou effacé : les blocs le relisent
    }
    partial void OnTimesChanged(int value) => _part.RowChanged();
    partial void OnNoteChanged(string? value) => _part.Designer.MarkDirty();

    partial void OnColorOptionChanged(YarnColorOption value)
    {
        OnPropertyChanged(nameof(HasColor));
        _part.Designer.MarkDirty();
    }

    partial void OnErrorTextChanged(string? value) => OnPropertyChanged(nameof(HasError));
    partial void OnFixTextChanged(string? value)
    {
        OnPropertyChanged(nameof(HasFix));
        OnPropertyChanged(nameof(FixLabel));
    }

    public string? FixLabel => FixText is null ? null : Translation.Format("Designer_Row_Fix", FixText);

    public bool HasError => ErrorText is not null;
    public bool HasFix => FixText is not null;

    public DesignRow ToDesign() => new(Id, Text.Trim(), Math.Clamp(Times, 1, PatternDesign.MaxRowTimes), ColorOption.Id,
        string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());

    [RelayCommand] private void MoveUp() => _part.MoveRow(this, -1);
    [RelayCommand] private void MoveDown() => _part.MoveRow(this, 1);
    [RelayCommand] private void InsertBelow() => _part.InsertRowAfter(this, new DesignRow(Guid.NewGuid(), string.Empty));
    [RelayCommand] private void Duplicate() => _part.InsertRowAfter(this, ToDesign() with { Id = Guid.NewGuid() });
    [RelayCommand] private void Delete() => _part.RemoveRow(this);
    [RelayCommand] private void ToggleNote() => IsNoteVisible = !IsNoteVisible;

    [RelayCommand]
    private void ApplyFix()
    {
        if (FixText is not null) Text = FixText;
    }
}
