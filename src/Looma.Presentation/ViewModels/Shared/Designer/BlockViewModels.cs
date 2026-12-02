// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Looma.Domain.Designer;
using Looma.Presentation.ViewModels.Base;

namespace Looma.Presentation.ViewModels.Shared.Designer;

/// <summary>
/// Un bloc de l'éditeur, situé par son chemin dans le rang. Modifier une valeur réécrit le texte du rang
/// sans reconstruire les blocs (la saisie garde le focus) ; insérer ou supprimer les reconstruit.
/// </summary>
public abstract partial class BlockViewModel(RowBlocksViewModel owner, IReadOnlyList<int> path) : ViewModelBase
{
    protected RowBlocksViewModel Owner { get; } = owner;

    public IReadOnlyList<int> Path { get; } = path;

    [ObservableProperty] public partial bool IsSelected { get; set; }

    /// <summary>Vrai pendant la construction : les valeurs initiales ne réécrivent pas le rang.</summary>
    protected bool Initializing { get; set; } = true;

    protected void Update(Func<NotationItem, NotationItem> fn)
    {
        if (!Initializing) Owner.Update(Path, fn);
    }

    [RelayCommand] private void Select() => Owner.Select(Path);
    [RelayCommand] private void Remove() => Owner.Remove(Path);
}

public partial class StitchBlockViewModel : BlockViewModel
{
    public StitchBlockViewModel(RowBlocksViewModel owner, IReadOnlyList<int> path, StitchItem item) : base(owner, path)
    {
        Abbr = item.Abbr;
        Count = item.Count;
        Initializing = false;
    }

    [ObservableProperty] public partial string Abbr { get; protected set; }
    [ObservableProperty] public partial int Count { get; set; }

    partial void OnCountChanged(int value) => Update(it => ((StitchItem)it) with { Count = Math.Max(1, value) });

    [RelayCommand] private void Increment() => Count++;
    [RelayCommand] private void Decrement() => Count = Math.Max(1, Count - 1);
}

/// <summary>Nombre de mailles d'une augmentation (« 3 dans 1 ») ou diminution (« 3 ens. »).</summary>
public sealed record IncDecCountOption(int N, string Label);

public sealed partial class IncDecBlockViewModel : StitchBlockViewModel
{
    public IncDecBlockViewModel(RowBlocksViewModel owner, IReadOnlyList<int> path, StitchItem item, IncDec incDec)
        : base(owner, path, item)
    {
        Initializing = true;
        IsIncrease = incDec.IsIncrease;
        CountOptions = Enumerable.Range(2, 8)
            .Select(n => new IncDecCountOption(n, Translation.Format(IsIncrease ? "Designer_Block_IncCount" : "Designer_Block_DecCount", n)))
            .ToList();
        Base = incDec.Base;
        CountOption = CountOptions.First(o => o.N == incDec.N);
        Initializing = false;
    }

    public bool IsIncrease { get; }

    public string Symbol => IsIncrease ? "⋎" : "⋏";

    public IReadOnlyList<string> Bases => Stitches.IncDecBases;

    public IReadOnlyList<IncDecCountOption> CountOptions { get; }

    [ObservableProperty] public partial string Base { get; set; }
    [ObservableProperty] public partial IncDecCountOption CountOption { get; set; }

    partial void OnBaseChanged(string value) => Rewrite();
    partial void OnCountOptionChanged(IncDecCountOption value) => Rewrite();

    private void Rewrite()
    {
        if (Initializing) return;
        Abbr = Stitches.IncDecAbbr(IsIncrease, CountOption.N, Base);
        Update(it => ((StitchItem)it) with { Abbr = Abbr });
    }
}

public sealed partial class RepeatBlockViewModel : BlockViewModel
{
    public RepeatBlockViewModel(RowBlocksViewModel owner, IReadOnlyList<int> path, RepeatItem item, ObservableCollection<BlockViewModel> children)
        : base(owner, path)
    {
        Children = children;
        UntilEnd = item.UntilEnd;
        Times = item.Times ?? 2;
        Initializing = false;
    }

    public ObservableCollection<BlockViewModel> Children { get; }

    [ObservableProperty] public partial int Times { get; set; }
    [ObservableProperty] public partial bool UntilEnd { get; set; }

    partial void OnTimesChanged(int value) => Rewrite();
    partial void OnUntilEndChanged(bool value) => Rewrite();

    private void Rewrite() => Update(it => ((RepeatItem)it) with { Times = UntilEnd ? null : Math.Max(1, Times) });

    [RelayCommand] private void Increment() => Times++;
    [RelayCommand] private void Decrement() => Times = Math.Max(1, Times - 1);
}

public sealed partial class NoteBlockViewModel : BlockViewModel
{
    public NoteBlockViewModel(RowBlocksViewModel owner, IReadOnlyList<int> path, NoteItem item) : base(owner, path)
    {
        Text = item.Text;
        Initializing = false;
    }

    [ObservableProperty] public partial string Text { get; set; }

    // les guillemets délimitent le texte dans la notation : on les retire à la saisie
    partial void OnTextChanged(string value) =>
        Update(_ => new NoteItem(new string(value.Where(c => c is not ('"' or '“' or '”' or '«' or '»')).ToArray())));
}

/// <summary>Un bouton de la palette (point, augmentation, répétition, texte…).</summary>
public sealed record PaletteEntry(string Label, string? Tip, IRelayCommand Command);
