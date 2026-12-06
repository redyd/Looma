// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Base;

namespace Looma.Presentation.ViewModels.Shared.Designer;

/// <summary>
/// Saisie d'un rang par blocs (mode simple). Le texte du rang reste la source de vérité : les blocs le relisent
/// et le réécrivent. Insertion : rien de sélectionné → fin du rang ; répétition sélectionnée → dedans ;
/// bloc sélectionné → juste après lui. La plus petite boîte cliquée gagne ; la boîte du rang revient au rang.
/// </summary>
public sealed partial class RowBlocksViewModel : ViewModelBase
{
    private readonly DesignRowViewModel _row;
    private readonly PatternType _technique;
    private IReadOnlyList<NotationItem> _items = [];

    public RowBlocksViewModel(DesignRowViewModel row, PatternType technique)
    {
        _row = row;
        _technique = technique;
        Palette = BuildPalette();
        Reload();
    }

    public ObservableCollection<BlockViewModel> Blocks { get; } = [];

    public IReadOnlyList<PaletteEntry> Palette { get; }

    public IReadOnlyList<int> Selection { get; private set; } = [];

    /// <summary>Vrai pendant que les blocs écrivent le texte du rang (pas de relecture en retour).</summary>
    public bool IsSyncing { get; private set; }

    [ObservableProperty] public partial bool IsUnreadable { get; set; }

    private List<PaletteEntry> BuildPalette()
    {
        var entries = Stitches.For(_technique)
            .Select(s => new PaletteEntry(s.Abbr, s.Name, new RelayCommand(() => InsertStitch(s.Abbr))))
            .ToList();
        if (_technique == PatternType.Crochet)
        {
            entries.Add(new PaletteEntry(Translation["Designer_Block_Increase"], null, new RelayCommand(() => InsertStitch("aug ms"))));
            entries.Add(new PaletteEntry(Translation["Designer_Block_Decrease"], null, new RelayCommand(() => InsertStitch("dim ms"))));
        }
        entries.Add(new PaletteEntry(Translation["Designer_Block_Repeat"], null, new RelayCommand(() => InsertItem(new RepeatItem([], 2)))));
        entries.Add(new PaletteEntry(Translation["Designer_Block_Text"], null, new RelayCommand(() => InsertItem(new NoteItem(string.Empty)))));
        entries.Add(new PaletteEntry(Translation["Designer_Block_EndOfRow"], Translation["Designer_Block_EndOfRowTip"], SelectRowCommand));
        return entries;
    }

    /// <summary>Relit le texte du rang (saisi en mode texte, corrigé, chargé).</summary>
    public void Reload()
    {
        var parsed = string.IsNullOrWhiteSpace(_row.Text) ? new RowParse([], null) : RowNotation.Parse(_row.Text, _technique);
        IsUnreadable = !parsed.IsSuccess;
        _items = parsed.Items ?? [];
        Selection = [];
        Rebuild();
    }

    public void InsertStitch(string abbr)
    {
        var (container, at) = RowBlocks.InsertionPoint(_items, Selection);
        var merged = at > 0 && RowBlocks.ContainerAt(_items, container)[at - 1] is StitchItem prev && prev.Abbr == abbr;
        _items = RowBlocks.InsertStitch(_items, container, abbr, at);
        Selection = [.. container, merged ? at - 1 : at];
        Commit(rebuild: true);
    }

    public void InsertItem(NotationItem item)
    {
        var (container, at) = RowBlocks.InsertionPoint(_items, Selection);
        (_items, var path) = RowBlocks.InsertItem(_items, container, item, at);
        Selection = path;
        Commit(rebuild: true);
    }

    internal void Update(IReadOnlyList<int> path, Func<NotationItem, NotationItem> fn)
    {
        _items = RowBlocks.UpdateAt(_items, path, fn);
        Commit(rebuild: false);
    }

    internal void Remove(IReadOnlyList<int> path)
    {
        _items = RowBlocks.RemoveAt(_items, path);
        Selection = [];
        Commit(rebuild: true);
    }

    internal void Select(IReadOnlyList<int> path)
    {
        Selection = path;
        MarkSelection();
        _row.Activate();
    }

    /// <summary>Clic sur la boîte du rang : on sort des répétitions, la suite s'ajoute en fin de rang.</summary>
    [RelayCommand]
    private void SelectRow() => Select([]);

    /// <summary>Texte illisible : on repart d'un rang vide.</summary>
    [RelayCommand]
    private void Restart() => _row.Text = string.Empty;

    private void Commit(bool rebuild)
    {
        IsSyncing = true;
        try { _row.Text = RowNotation.Format(RowBlocks.Prune(_items)); } // une répétition vide n'est pas écrite
        finally { IsSyncing = false; }
        if (rebuild) Rebuild();
        _row.Activate();
    }

    private void Rebuild()
    {
        Blocks.Clear();
        foreach (var block in Build(_items, [])) Blocks.Add(block);
        MarkSelection();
    }

    private void MarkSelection()
    {
        foreach (var block in Walk(Blocks)) block.IsSelected = Selection.Count > 0 && block.Path.SequenceEqual(Selection);
    }

    private IEnumerable<BlockViewModel> Build(IReadOnlyList<NotationItem> items, IReadOnlyList<int> parent) =>
        items.Select<NotationItem, BlockViewModel>((it, i) =>
        {
            IReadOnlyList<int> path = [.. parent, i];
            return it switch
            {
                StitchItem s when Stitches.Find(_technique, s.Abbr)?.IncDec is { } inc => new IncDecBlockViewModel(this, path, s, inc),
                StitchItem s => new StitchBlockViewModel(this, path, s),
                RepeatItem r => new RepeatBlockViewModel(this, path, r, new ObservableCollection<BlockViewModel>(Build(r.Items, path))),
                NoteItem n => new NoteBlockViewModel(this, path, n),
                _ => throw new ArgumentOutOfRangeException(nameof(items))
            };
        }).ToList();

    private static IEnumerable<BlockViewModel> Walk(IEnumerable<BlockViewModel> blocks) =>
        blocks.SelectMany(b => b is RepeatBlockViewModel r ? [b, .. Walk(r.Children)] : new[] { b });
}
