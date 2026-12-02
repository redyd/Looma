// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;

namespace Looma.Presentation.ViewModels.Shared.Designer;

/// <summary>Photo d'un patron ou d'une partie : un document du patron (<see cref="Path"/> null si le fichier manque).</summary>
public sealed class DesignPhotoViewModel
{
    private readonly ObservableCollection<DesignPhotoViewModel> _owner;
    private readonly Action _changed;

    public DesignPhotoViewModel(Guid id, string? path, ObservableCollection<DesignPhotoViewModel> owner, Action changed)
    {
        Id = id;
        Path = path;
        _owner = owner;
        _changed = changed;
        RemoveCommand = new RelayCommand(Remove);
        MoveLeftCommand = new RelayCommand(() => Move(-1), () => Index > 0);
        MoveRightCommand = new RelayCommand(() => Move(1), () => Index >= 0 && Index < _owner.Count - 1);
        owner.CollectionChanged += (_, _) =>
        {
            MoveLeftCommand.NotifyCanExecuteChanged();
            MoveRightCommand.NotifyCanExecuteChanged();
        };
    }

    public Guid Id { get; }

    public string? Path { get; }

    private int Index => _owner.IndexOf(this);

    /// <summary>Retire la photo de la fiche ; le document reste dans les documents du patron.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Avance la photo d'un cran (vers la couverture pour les photos du patron).</summary>
    public IRelayCommand MoveLeftCommand { get; }

    public IRelayCommand MoveRightCommand { get; }

    private void Remove()
    {
        _owner.Remove(this);
        _changed();
    }

    private void Move(int delta)
    {
        var from = Index;
        _owner.Move(from, from + delta);
        _changed();
    }
}
