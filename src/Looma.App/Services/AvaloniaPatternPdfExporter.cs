// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Looma.Domain.Core;
using Looma.Presentation.Services;
using Looma.Presentation.ViewModels.Shared.Designer;
using Looma.Views.UserControls.Designer;

namespace Looma.App.Services;

public sealed class AvaloniaPatternPdfExporter(TranslationService translation) : IPatternPdfExporter
{
    public async Task<ResultT<string?>> ExportAsync(SheetDocument document)
    {
        if (GetWindow() is not { } window) return ResultT<string?>.Ok(null);

        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = translation["Designer_Pdf_PickerTitle"],
            SuggestedFileName = SafeFileName(document.Title) + ".pdf",
            DefaultExtension = "pdf",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(translation["Designer_Pdf_FileType"]) { Patterns = ["*.pdf"], MimeTypes = ["application/pdf"] }]
        });
        if (file?.TryGetLocalPath() is not { } path) return ResultT<string?>.Ok(null);

        // fichier temporaire puis renommage : jamais de PDF à moitié écrit à la place de l'ancien
        var temp = path + ".tmp";
        var palette = DesignerPalettes.Sheet(); // ressources lues sur le thread UI
        try
        {
            await Task.Run(() =>
            {
                using (var stream = File.Create(temp)) SheetPainter.WritePdf(document, stream, palette);
                File.Move(temp, path, overwrite: true);
            });
            return ResultT<string?>.Ok(path);
        }
        catch (Exception ex)
        {
            try { File.Delete(temp); } catch (IOException) { }
            return ResultT<string?>.Failure(translation.Format("Designer_Notifications_PdfFailed", ex.Message));
        }
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return safe.Length == 0 ? "patron" : safe;
    }

    private static TopLevel? GetWindow() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.Windows.FirstOrDefault(window => window.IsActive) ?? desktop.MainWindow
            : null;
}
