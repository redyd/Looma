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
using Looma.Domain.Request;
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
    INotificationService notifications,
    IDocumentService documentService,
    IDocumentFilePicker photoPicker,
    IPatternPdfExporter pdfExporter,
    IProjectService projectService) : PageViewModelBase
{
    private readonly Dictionary<Guid, string> _imagePaths = [];
    private int _patternId;
    private PatternDesign _original = new();
    private IReadOnlyList<Wool> _wools = [];
    private bool _loading;
    private bool _textModeLoaded;

    public PatternType Technique { get; private set; }

    public bool IsSupported => Technique is PatternType.Crochet or PatternType.Tricot;

    /// <summary>« Créer mon patron » : le patron n'existe pas encore, il est créé au premier enregistrement.</summary>
    public bool IsCreating => _patternId == 0;

    /// <summary>Création : on choisit d'abord la technique (elle détermine les points disponibles).</summary>
    [ObservableProperty] public partial bool IsChoosingTechnique { get; set; }

    public bool IsEditorVisible => IsSupported && !IsChoosingTechnique;

    public IReadOnlyList<YarnColorOption> ColorOptions { get; } =
    [
        new(null, TranslationService.Current["Designer_Color_None"], "#00000000"),
        .. YarnColors.All.Select(c => new YarnColorOption(c.Id, TranslationService.Current[$"Designer_Color_{c.Id}"], c.Hex))
    ];

    public ObservableCollection<DesignPartViewModel> Parts { get; } = [];

    /// <summary>Photos du patron ; la première sert de couverture.</summary>
    public ObservableCollection<DesignPhotoViewModel> Photos { get; } = [];

    /// <summary>Aperçu de la fiche, reconstruit à chaque modification.</summary>
    [ObservableProperty] public partial SheetDocument? Sheet { get; set; }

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

    public void InitCreate()
    {
        _patternId = 0;
        PatternName = string.Empty;
        Title = Translation["Designer_CreateTitle"];
        Technique = PatternType.Crochet;
        IsChoosingTechnique = true;
        OnPropertyChanged(nameof(IsCreating));
        OnPropertyChanged(nameof(IsEditorVisible));
    }

    [RelayCommand]
    private void ChooseTechnique(PatternType technique)
    {
        _loading = true;
        Technique = technique;
        _original = new PatternDesign { Parts = [NewPart(1)] };
        Parts.Clear();
        foreach (var part in _original.Parts) Parts.Add(new DesignPartViewModel(this, part));
        IsChoosingTechnique = false;
        OnPropertyChanged(nameof(IsSupported));
        OnPropertyChanged(nameof(IsEditorVisible));
        OnPropertyChanged(nameof(GaugeStitchesLabel));
        OnPropertyChanged(nameof(HelpStitches));
        _loading = false;
        IsDirty = true;
        RefreshSheet();
    }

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
        _imagePaths.Clear();
        foreach (var doc in pattern.Documents)
            if (doc.StoragePath is { } path) _imagePaths[doc.Id] = path;
        Photos.Clear();
        foreach (var id in _original.ImageIds) Photos.Add(NewPhoto(id, Photos));
        Parts.Clear();
        foreach (var part in _original.Parts)
            Parts.Add(new DesignPartViewModel(this, part, _original.SchematicPartIds?.Contains(part.Id) ?? true));

        OnPropertyChanged(nameof(IsSupported));
        OnPropertyChanged(nameof(IsCreating));
        OnPropertyChanged(nameof(IsEditorVisible));
        OnPropertyChanged(nameof(GaugeStitchesLabel));
        OnPropertyChanged(nameof(HelpStitches));
        _loading = false;
        IsDirty = pattern.Design is null;
        RefreshSheet();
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
        if (_loading) return;
        IsDirty = true;
        RefreshSheet();
    }

    // ponytail: fiche reconstruite à chaque frappe ; ajouter un délai si les gros patrons rament
    private void RefreshSheet() =>
        Sheet = IsEditorVisible ? PatternSheetBuilder.Build(PatternName, Technique, BuildDesign(), _imagePaths) : null;

    internal DesignPhotoViewModel NewPhoto(Guid id, ObservableCollection<DesignPhotoViewModel> owner) =>
        new(id, _imagePaths.GetValueOrDefault(id), owner, MarkDirty);

    /// <summary>
    /// Ajoute des photos choisies par l'utilisateur comme documents du patron (créé d'abord s'il ne l'est pas encore).
    /// </summary>
    internal async Task AddPhotosToAsync(ObservableCollection<DesignPhotoViewModel> owner)
    {
        var files = await photoPicker.PicksAsync(DocumentPickerMode.Images);
        if (files.Count == 0) return;
        if (IsCreating && !await SaveCoreAsync()) return;

        var added = await documentService.AddAllAsync(files.Select(f => new CreateDocumentRequest(f, null, _patternId)).ToList());
        if (added.Failed || added.Value is null)
        {
            notifications.Error(added.Error ?? Translation["Designer_Notifications_UnableToAddPhotos"]);
            return;
        }
        foreach (var doc in added.Value)
        {
            if (doc.StoragePath is { } path) _imagePaths[doc.Id] = path;
            owner.Add(NewPhoto(doc.Id, owner));
        }
        MarkDirty();
    }

    [RelayCommand]
    private Task AddPhotosAsync() => AddPhotosToAsync(Photos);

    /// <summary>Enregistre d'abord, puis suit le patron dans son projet en cours (ou propose d'en créer un).</summary>
    [RelayCommand]
    private async Task FollowAsync()
    {
        if (IsDirty && !await SaveCoreAsync()) return;
        if (IsCreating) return;
        var pattern = await patternService.GetByIdAsync(_patternId);
        if (pattern.Failed || pattern.Value is null)
        {
            notifications.Error(pattern.Error ?? Translation.Format("Patterns_Errors_PatternNotFound", _patternId));
            return;
        }
        if (!PatternFollowLauncher.CanFollow(pattern.Value))
        {
            notifications.Info(Translation["Follow_NoRows"]);
            return;
        }
        await PatternFollowLauncher.FollowAsync(pattern.Value, nav, projectService, notifications);
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (Sheet is not { } sheet) return;
        var result = await pdfExporter.ExportAsync(sheet);
        if (result.Failed) notifications.Error(result.Error ?? Translation.Format("Designer_Notifications_PdfFailed", "—"));
        else if (result.Value is { } path) notifications.Success(Translation.Format("Designer_Notifications_PdfExported", path));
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
    partial void OnPatternNameChanged(string value) => MarkDirty();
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
    private void DrawAll() => SetDrawn(true);

    [RelayCommand]
    private void DrawNone() => SetDrawn(false);

    private void SetDrawn(bool drawn)
    {
        foreach (var part in Parts) part.IsDrawn = drawn;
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
            ImageIds = Photos.Select(p => p.Id).ToList(),
            // null = toutes : une partie ajoutée plus tard est dessinée par défaut
            SchematicPartIds = Parts.All(p => p.IsDrawn) ? null : Parts.Where(p => p.IsDrawn).Select(p => p.Id).ToList()
        };
    }

    [RelayCommand]
    private Task SaveAsync() => SaveCoreAsync();

    private async Task<bool> SaveCoreAsync()
    {
        if (!IsSupported || IsChoosingTechnique) return false;
        IsBusy = true;
        try
        {
            if (IsCreating && !await CreatePatternAsync()) return false;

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

    private async Task<bool> CreatePatternAsync()
    {
        var name = string.IsNullOrWhiteSpace(PatternName) ? Translation["Designer_DefaultPatternName"] : PatternName.Trim();
        var created = await patternService.AddAsync(new CreatePatternRequest(name, null, null, Technique, true));
        if (created.Failed || created.Value is null)
        {
            notifications.Error(created.Error ?? Translation["Designer_Notifications_UnableToSave"]);
            return false;
        }

        _patternId = created.Value.Id;
        PatternName = created.Value.Name;
        Title = Translation.Format("Designer_Title", created.Value.Name);
        OnPropertyChanged(nameof(IsCreating));
        return true;
    }

    /// <summary>Quitter enregistre d'abord : on ne perd jamais une saisie en revenant en arrière.</summary>
    [RelayCommand]
    private async Task GoBackAsync()
    {
        if (IsDirty && IsEditorVisible && !await SaveCoreAsync()) return;
        nav.GoBack();
    }
}
