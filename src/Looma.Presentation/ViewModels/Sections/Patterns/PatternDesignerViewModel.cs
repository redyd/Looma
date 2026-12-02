// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Domain.IServices;
using Looma.Presentation.Navigation;
using Looma.Presentation.Notifications;
using Looma.Presentation.Services;
using Looma.Presentation.ViewModels.Base;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Presentation.ViewModels.Sections.Patterns;

/// <summary>Conception d'un patron : présentation, matériel, parties et rangs avec comptage en direct.</summary>
public partial class PatternDesignerViewModel(
    INavigationService nav,
    IPatternService patternService,
    IWoolService woolService,
    ISettingsService settingsService,
    INotificationService notifications) : PageViewModelBase
{
    private int _patternId;
    private PatternDesign _original = new();
    private IReadOnlyList<Wool> _wools = [];
    private bool _loading;
    private bool _textModeLoaded;

    public PatternType Technique { get; private set; }

    public bool IsSupported => Technique is PatternType.Crochet or PatternType.Tricot;

    public IReadOnlyList<YarnColorOption> ColorOptions { get; } =
    [
        new(null, TranslationService.Current["Designer_Color_None"], "#00000000"),
        .. YarnColors.All.Select(c => new YarnColorOption(c.Id, TranslationService.Current[$"Designer_Color_{c.Id}"], c.Hex))
    ];

    public ObservableCollection<DesignPartViewModel> Parts { get; } = [];

    [ObservableProperty] public partial string PatternName { get; set; } = string.Empty;
    [ObservableProperty] public partial string? Description { get; set; }
    [ObservableProperty] public partial string? Yarn { get; set; }
    [ObservableProperty] public partial string? Tool { get; set; }
    [ObservableProperty] public partial int GaugeStitches { get; set; }
    [ObservableProperty] public partial int GaugeRows { get; set; }
    [ObservableProperty] public partial bool IsDirty { get; set; }
    [ObservableProperty] public partial bool IsHelpVisible { get; set; }

    /// <summary>Mode avancé : un champ texte par rang au lieu des blocs (préférence mémorisée).</summary>
    [ObservableProperty] public partial bool IsTextMode { get; set; }

    [ObservableProperty] public partial DesignRowViewModel? ActiveRow { get; set; }
    [ObservableProperty] public partial IReadOnlyList<string> WoolSuggestions { get; set; } = [];

    public Gauge? Gauge => GaugeStitches > 0 && GaugeRows > 0 ? new Gauge(GaugeStitches, GaugeRows) : null;

    public string GaugeStitchesLabel => Translation[Technique == PatternType.Crochet ? "Designer_Gauge_StitchesCrochet" : "Designer_Gauge_Stitches"];

    /// <summary>Aide du mode texte : syntaxe puis points de la technique.</summary>
    public IReadOnlyList<StitchDef> HelpStitches => Stitches.For(Technique);

    public void Load(Pattern pattern)
    {
        _loading = true;
        _patternId = pattern.Id;
        Technique = pattern.Type;
        PatternName = pattern.Name;
        Title = Translation.Format("Designer_Title", pattern.Name);
        _original = pattern.Design ?? new PatternDesign
        {
            Parts = [NewPart(1)]
        };

        Description = _original.Description;
        Yarn = _original.Yarn;
        Tool = _original.Tool;
        GaugeStitches = _original.Gauge?.Stitches ?? 0;
        GaugeRows = _original.Gauge?.Rows ?? 0;
        Parts.Clear();
        foreach (var part in _original.Parts)
            Parts.Add(new DesignPartViewModel(this, part));

        OnPropertyChanged(nameof(IsSupported));
        OnPropertyChanged(nameof(GaugeStitchesLabel));
        OnPropertyChanged(nameof(HelpStitches));
        _loading = false;
        IsDirty = pattern.Design is null;
    }

    public override async void OnNavigatedTo()
    {
        var textMode = await settingsService.GetDesignerTextModeAsync();
        _textModeLoaded = true;
        if (textMode.Succeeded) IsTextMode = textMode.Value;

        var wools = await woolService.GetAllAsync();
        if (wools.Failed || wools.Value is null) return; // les suggestions sont facultatives
        _wools = wools.Value;
        WoolSuggestions = _wools.Select(WoolLabel).Distinct().Order().ToList();
    }

    private static string WoolLabel(Wool w) => $"{w.Brand} {w.Name}".Trim();

    internal void MarkDirty()
    {
        if (!_loading) IsDirty = true;
    }

    partial void OnIsTextModeChanged(bool value)
    {
        foreach (var row in Parts.SelectMany(p => p.Rows)) row.RaiseModeChanged();
        if (_textModeLoaded) _ = settingsService.SetDesignerTextModeAsync(value);
    }

    partial void OnActiveRowChanged(DesignRowViewModel? oldValue, DesignRowViewModel? newValue)
    {
        oldValue?.RaiseModeChanged();
        newValue?.RaiseModeChanged();
    }

    partial void OnDescriptionChanged(string? value) => MarkDirty();
    partial void OnYarnChanged(string? value) => MarkDirty();
    partial void OnToolChanged(string? value) => MarkDirty();
    partial void OnGaugeStitchesChanged(int value) => GaugeChanged();
    partial void OnGaugeRowsChanged(int value) => GaugeChanged();

    private void GaugeChanged()
    {
        foreach (var part in Parts) part.Recompute(); // les dimensions dépendent de l'échantillon
        MarkDirty();
    }

    private DesignPart NewPart(int number) =>
        new(Guid.NewGuid(), Translation.Format("Designer_Part_DefaultName", number), Construction.Flat, 20, []);

    [RelayCommand]
    private void AddPart()
    {
        Parts.Add(new DesignPartViewModel(this, NewPart(Parts.Count + 1)));
        MarkDirty();
    }

    internal void RemovePart(DesignPartViewModel part)
    {
        Parts.Remove(part);
        MarkDirty();
    }

    [RelayCommand]
    private void ToggleHelp() => IsHelpVisible = !IsHelpVisible;

    public PatternDesign BuildDesign()
    {
        var yarn = string.IsNullOrWhiteSpace(Yarn) ? null : Yarn.Trim();
        var parts = Parts.Select((p, i) => p.ToDesign(i)).ToList();
        return _original with
        {
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            Yarn = yarn,
            WoolId = _wools.FirstOrDefault(w => WoolLabel(w) == yarn)?.Id
                     ?? (yarn == _original.Yarn ? _original.WoolId : null),
            Tool = string.IsNullOrWhiteSpace(Tool) ? null : Tool.Trim(),
            Gauge = Gauge,
            Parts = parts,
            SchematicPartIds = _original.SchematicPartIds?.Where(id => parts.Any(p => p.Id == id)).ToList()
        };
    }

    [RelayCommand]
    private Task SaveAsync() => SaveCoreAsync();

    private async Task<bool> SaveCoreAsync()
    {
        if (_patternId == 0 || !IsSupported) return false;
        IsBusy = true;
        try
        {
            var design = BuildDesign();
            var result = await patternService.UpdateDesignAsync(_patternId, design);
            if (result.Failed)
            {
                notifications.Error(result.Error ?? Translation["Designer_Notifications_UnableToSave"]);
                return false;
            }

            _original = design;
            IsDirty = false;
            notifications.Success(Translation["Designer_Notifications_Saved"]);
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Quitter enregistre d'abord : on ne perd jamais une saisie en revenant en arrière.</summary>
    [RelayCommand]
    private async Task GoBackAsync()
    {
        if (IsDirty && IsSupported && !await SaveCoreAsync()) return;
        nav.GoBack();
    }
}
