// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Entities;
using Looma.Domain.IServices;
using Looma.Presentation.Navigation;
using Looma.Presentation.Notifications;
using Looma.Presentation.Services;
using Looma.Presentation.ViewModels.Sections.Projects;

namespace Looma.Presentation.ViewModels.Sections.Patterns;

/// <summary>
/// « Suivre le patron » depuis la section Patrons : la progression appartient à un projet,
/// on ouvre donc le projet en cours du patron (sinon en pause), ou on propose d'en créer un.
/// </summary>
public static class PatternFollowLauncher
{
    public static bool CanFollow(Pattern pattern) =>
        pattern is { Type: PatternType.Crochet or PatternType.Tricot, Design: { } design } && design.Parts.Any(p => p.Rows.Count > 0);

    /// <summary>Projet suivi : le plus récent en cours, sinon le plus récent en pause ; null s'il n'y en a pas.</summary>
    public static PatternProject? ProjectToFollow(Pattern pattern) =>
        pattern.Projects.Where(p => p.Status == Status.InProgress).MaxBy(p => p.Id)
        ?? pattern.Projects.Where(p => p.Status == Status.Paused).MaxBy(p => p.Id);

    public static async Task FollowAsync(Pattern pattern, INavigationService nav, IProjectService projectService, INotificationService notifications)
    {
        var t = TranslationService.Current;
        if (ProjectToFollow(pattern) is not { } summary)
        {
            notifications.Info(t["Follow_Notifications_CreateProject"]);
            nav.NavigateTo<ProjectsFormViewModel>(vm => vm.InitCreate(pattern));
            return;
        }

        var project = await projectService.GetByIdAsync(summary.Id);
        if (project.Failed || project.Value is null)
        {
            notifications.Error(project.Error ?? t["Projects_Notifications_UnableToOpenProject"]);
            return;
        }
        nav.NavigateTo<PatternFollowViewModel>(vm => vm.Load(project.Value));
    }
}
