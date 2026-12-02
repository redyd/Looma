// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using CommunityToolkit.Mvvm.ComponentModel;
using Avalonia.Threading;
using Looma.Presentation.Services;

namespace Looma.Presentation.ViewModels.Base;

/// <summary>Base des écrans : <see cref="ObservableValidator"/> pour afficher les erreurs de saisie sous les champs.</summary>
public abstract class ViewModelBase : ObservableValidator
{
    public TranslationService Translation => TranslationService.Current;

    protected static void RunOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.Post(action);
    }
}
