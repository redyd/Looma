// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Presentation.ViewModels.Shared.Designer;

namespace Looma.Presentation.Services;

public interface IPatternPdfExporter
{
    /// <summary>Demande où enregistrer puis écrit la fiche en PDF ; renvoie le chemin, ou null si l'utilisateur annule.</summary>
    Task<ResultT<string?>> ExportAsync(SheetDocument document);
}
