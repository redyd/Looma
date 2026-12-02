// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;

namespace Looma.Presentation.ViewModels.Shared.Designer;

/// <summary>Photo d'un patron ou d'une partie : un document du patron (<see cref="Path"/> null si le fichier manque).</summary>
public sealed class DesignPhotoViewModel(Guid id, string? path, ObservableCollection<DesignPhotoViewModel> owner, Action changed)
{
    public Guid Id { get; } = id;

    public string? Path { get; } = path;

    /// <summary>Retire la photo de la fiche ; le document reste dans les documents du patron.</summary>
    public IRelayCommand RemoveCommand { get; } = new RelayCommand(() =>
    {
        owner.Remove(owner.First(p => p.Id == id));
        changed();
    });
}
