// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Base;
using Looma.Presentation.ViewModels.Sections.Patterns;

namespace Looma.Presentation.ViewModels.Shared.Designer;

/// <summary>Une partie en cours d'édition : ses rangs sont recomptés à chaque modification.</summary>
public partial class DesignPartViewModel : ViewModelBase
{
    private readonly IReadOnlyList<Guid>? _imageIds;
    private readonly bool _ready; // les rangs n'existent pas encore pendant la construction

    public DesignPartViewModel(PatternDesignerViewModel designer, DesignPart part, bool isDrawn = true)
    {
        Designer = designer;
        IsDrawn = isDrawn;
        Id = part.Id;
        _imageIds = part.ImageIds;
        Name = part.Name;
        Construction = part.Construction;
        StartCount = part.StartCount;
        Rows = new ObservableCollection<DesignRowViewModel>(part.Rows.Select(r => new DesignRowViewModel(this, r)));
        _ready = true;
        Recompute();
    }

    public PatternDesignerViewModel Designer { get; }

    public Guid Id { get; }

    public ObservableCollection<DesignRowViewModel> Rows { get; }

    public IReadOnlyList<Construction> Constructions { get; } = Enum.GetValues<Construction>();

    [ObservableProperty] public partial string Name { get; set; }
    [ObservableProperty] public partial Construction Construction { get; set; }
    [ObservableProperty] public partial int StartCount { get; set; }

    [ObservableProperty] public partial string StartLine { get; set; } = string.Empty;
    [ObservableProperty] public partial string? Dimensions { get; set; }

    /// <summary>Partie dessinée dans la section schémas de la fiche.</summary>
    [ObservableProperty] public partial bool IsDrawn { get; set; }

    [ObservableProperty] public partial ChartModel? Chart { get; set; }
    [ObservableProperty] public partial string? ChartNote { get; set; }

    public string StartCountLabel => Construction == Construction.Round
        ? Translation["Designer_Part_StartCountRound"]
        : Translation[Designer.Technique == PatternType.Tricot ? "Designer_Part_StartCountCastOn" : "Designer_Part_StartCountChain"];

    partial void OnNameChanged(string value)
    {
        if (_ready) Designer.MarkDirty();
    }

    partial void OnIsDrawnChanged(bool value)
    {
        if (_ready) Designer.MarkDirty();
    }

    partial void OnConstructionChanged(Construction value)
    {
        OnPropertyChanged(nameof(StartCountLabel));
        RowChanged();
    }

    partial void OnStartCountChanged(int value) => RowChanged();

    internal void RowChanged()
    {
        if (!_ready) return;
        Recompute();
        Designer.MarkDirty();
    }

    /// <summary>Recalcule libellés, comptes, erreurs et corrections proposées de tous les rangs.</summary>
    public void Recompute()
    {
        var tech = Designer.Technique;
        var part = ToDesign();
        var computed = PatternEngine.ComputePart(part, tech);

        for (var i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            var c = computed.Rows[i];
            var before = computed.Counts[c.First - 1];
            row.Label = c.IsRepeated
                ? Translation.Format("Designer_Row_LabelRange", c.First, c.Last)
                : Translation.Format("Designer_Row_Label", c.First);
            row.ErrorText = c.Error?.Message;
            row.StatusText = c.Error is null ? Translation.Format("Designer_Row_Status", before, c.Count) : null;
            row.FixText = c.Error is not null && RowNotation.Parse(row.Text, tech).Items is { } items
                && RowBlocks.SuggestFix(items, tech, before) is { } fix
                ? RowNotation.Format(fix)
                : null;
        }

        StartLine = Construction == Construction.Round && StartCount == 0
            ? Translation["Designer_Start_MagicRing"]
            : Translation.Format(tech == PatternType.Tricot ? "Designer_Start_CastOn" : "Designer_Start_Chain", StartCount);
        Dimensions = FormatDimensions(PatternEngine.Dimensions(computed.Counts, Designer.Gauge, Construction));
        Chart = ChartLayout.Build(part, tech);
        ChartNote = Chart switch
        {
            null => null,
            { Slices: > 0 } c => Translation.Format("Designer_Chart_NoteSlice", c.Slices),
            { Mode: ChartMode.Round } => Translation["Designer_Chart_NoteRound"],
            { Mode: ChartMode.Rows } => Translation["Designer_Chart_NoteRows"],
            _ => Translation["Designer_Chart_NoteGrid"]
        };
    }

    private string? FormatDimensions(PartDimensions? d)
    {
        if (d is null) return null;
        if (d.WidthCm is not { } width || d.HeightCm is not { } height)
            return Translation.Format("Designer_Dimensions_Stitches", d.MaxStitches, d.Rows);
        string Cm(double v) => v.ToString("0.0", CultureInfo.CurrentCulture);
        return Translation.Format(d.IsDiameter ? "Designer_Dimensions_Diameter" : "Designer_Dimensions_Width", Cm(width), Cm(height));
    }

    public DesignPart ToDesign(int index = 0) => new(
        Id,
        string.IsNullOrWhiteSpace(Name) ? Translation.Format("Designer_Part_DefaultName", index + 1) : Name.Trim(),
        Construction,
        Math.Clamp(StartCount, 0, PatternEngine.MaxOps),
        Rows.Select(r => r.ToDesign()).ToList(),
        _imageIds);

    internal void MoveRow(DesignRowViewModel row, int delta)
    {
        var i = Rows.IndexOf(row);
        var j = i + delta;
        if (i < 0 || j < 0 || j >= Rows.Count) return;
        Rows.Move(i, j);
        RowChanged();
    }

    internal void InsertRowAfter(DesignRowViewModel row, DesignRow newRow)
    {
        Rows.Insert(Rows.IndexOf(row) + 1, new DesignRowViewModel(this, newRow));
        RowChanged();
    }

    internal void RemoveRow(DesignRowViewModel row)
    {
        Rows.Remove(row);
        RowChanged();
    }

    [RelayCommand]
    private void AddRow()
    {
        Rows.Add(new DesignRowViewModel(this, new DesignRow(Guid.NewGuid(), string.Empty)));
        RowChanged();
    }

    [RelayCommand]
    private void Remove() => Designer.RemovePart(this);
}
