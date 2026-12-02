// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Entities;
using Looma.Domain.Repositories;
using Looma.Domain.Request;
using Looma.Infrastructure.Entity;
using Looma.Infrastructure.Mapping;
using Looma.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Looma.Domain.Localization;

namespace Looma.Infrastructure.Repositories;

public class ProjectRepository(LoomaDbContext context, AppPaths pathManager) : IProjectRepository
{
    public async Task<ResultT<IReadOnlyList<Project>>> GetAllAsync()
    {
        try
        {
            var entities = await IncludeDetails(context.Projects)
                .OrderBy(p => p.BeginDate == null)
                .ThenBy(p => p.BeginDate)
                .ThenBy(p => p.Name)
                .ToListAsync();

            if (DocumentMetadataBackfill.Apply(entities.SelectMany(p => p.Files), pathManager))
                await context.SaveChangesAsync();

            return ResultT<IReadOnlyList<Project>>.Ok(entities.Select(p => ApplyFileMetadata(p.ToDomain())).ToList());
        }
        catch (Exception ex)
        {
            return ResultT<IReadOnlyList<Project>>.Failure(Localizer.Format("Errors_UnableToLoadProjects", ex.Message));
        }
    }

    public async Task<ResultT<Project>> GetByIdAsync(int id)
    {
        try
        {
            var entity = await IncludeDetails(context.Projects)
                .FirstOrDefaultAsync(p => p.ProjectId == id);

            if (entity is not null && DocumentMetadataBackfill.Apply(entity.Files, pathManager))
                await context.SaveChangesAsync();

            return entity is null
                ? ResultT<Project>.NotFound(Localizer.Format("Errors_ProjectNotFound", id))
                : ResultT<Project>.Ok(ApplyFileMetadata(entity.ToDomain()));
        }
        catch (Exception ex)
        {
            return ResultT<Project>.Failure(Localizer.Format("Errors_UnableToLoadProject", id, ex.Message));
        }
    }

    public async Task<ResultT<Project>> AddAsync(CreateProjectRequest request)
    {
        try
        {
            var name = request.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
                return ResultT<Project>.Failure(Localizer.Get("Errors_InvalidProjectName"));

            if (request.PatternId.HasValue && !await context.Patterns.AnyAsync(p => p.PatternId == request.PatternId.Value))
                return ResultT<Project>.NotFound(Localizer.Format("Errors_PatternNotFound", request.PatternId));

            var woolIds = request.WoolIds.Distinct().ToList();
            if (!await AllWoolsExistAsync(woolIds))
                return ResultT<Project>.Failure(Localizer.Get("Errors_WoolsNotFound"));

            var entity = new ProjectEntity
            {
                Name = name,
                Status = request.Status,
                Note = NormalizeOptional(request.Note),
                BeginDate = request.BeginDate,
                EndDate = request.EndDate,
                PatternId = request.PatternId,
                WoolsForProjects = [.. woolIds.Select(woolId => new WoolsForProjectEntity { WoolId = woolId, StockUsed = 0, StockAlreadyUsed = 0 })]
            };

            context.Projects.Add(entity);
            await context.SaveChangesAsync();
            return await GetByIdAsync(entity.ProjectId);
        }
        catch (DbUpdateException ex)
        {
            return ResultT<Project>.Failure(Localizer.Format("Errors_UnableToAddProject", ex.Message));
        }
        catch (Exception ex)
        {
            return ResultT<Project>.Failure(Localizer.Format("Errors_UnableToAddProject", ex.Message));
        }
    }

    public async Task<ResultT<Project>> UpdateAsync(UpdateProjectRequest request)
    {
        try
        {
            var entity = await context.Projects
                .Include(p => p.WoolsForProjects)
                .ThenInclude(w => w.WoolEntity)
                .FirstOrDefaultAsync(p => p.ProjectId == request.Id);
            if (entity is null)
                return ResultT<Project>.NotFound(Localizer.Format("Errors_ProjectNotFound", request.Id));

            var name = request.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
                return ResultT<Project>.Failure(Localizer.Get("Errors_InvalidProjectName"));

            if (request.PatternId.HasValue && !await context.Patterns.AnyAsync(p => p.PatternId == request.PatternId.Value))
                return ResultT<Project>.NotFound(Localizer.Format("Errors_PatternNotFound", request.PatternId));

            var woolIds = request.WoolIds.Distinct().ToList();
            if (!await AllWoolsExistAsync(woolIds))
                return ResultT<Project>.Failure(Localizer.Get("Errors_WoolsNotFound"));

            entity.Name = name;
            entity.Status = request.Status;
            entity.Note = NormalizeOptional(request.Note);
            entity.BeginDate = request.BeginDate;
            entity.EndDate = request.EndDate;
            if (entity.PatternId != request.PatternId)
                entity.PatternProgress = null; // la progression suivait les parties de l'ancien patron
            entity.PatternId = request.PatternId;
            SyncWools(entity, woolIds);

            await context.SaveChangesAsync();
            return await GetByIdAsync(entity.ProjectId);
        }
        catch (DbUpdateException ex)
        {
            return ResultT<Project>.Failure(Localizer.Format("Errors_UnableToUpdateProject", request.Id, ex.Message));
        }
        catch (Exception ex)
        {
            return ResultT<Project>.Failure(Localizer.Format("Errors_UnableToUpdateProject", request.Id, ex.Message));
        }
    }

    public async Task<Result> UpdatePatternProgressAsync(int projectId, Guid partId, int row)
    {
        try
        {
            var entity = await context.Projects.FirstOrDefaultAsync(p => p.ProjectId == projectId);
            if (entity is null)
                return Result.NotFound(Localizer.Format("Errors_ProjectNotFound", projectId));

            var progress = new Dictionary<Guid, int>(DesignJson.ReadProgress(entity.PatternProgress)) { [partId] = row };
            entity.PatternProgress = DesignJson.WriteProgress(progress);
            await context.SaveChangesAsync();
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Failure(Localizer.Format("Errors_UnableToUpdateProject", projectId, ex.Message));
        }
    }

    public async Task<Result> DeleteAsync(int id)
    {
        try
        {
            var entity = await context.Projects
                .Include(p => p.Files)
                .FirstOrDefaultAsync(p => p.ProjectId == id);
            if (entity is null)
                return Result.NotFound(Localizer.Format("Errors_ProjectNotFound", id));

            var documentIds = entity.Files.Select(d => d.DocumentId).ToList();
            context.Documents.RemoveRange(entity.Files);
            context.Projects.Remove(entity);
            await context.SaveChangesAsync();

            foreach (var documentId in documentIds)
                pathManager.TryDeleteDocumentFile(documentId);

            return Result.Ok();
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Localizer.Format("Errors_UnableToDeleteProject", id, ex.Message));
        }
        catch (Exception ex)
        {
            return Result.Failure(Localizer.Format("Errors_UnableToDeleteProject", id, ex.Message));
        }
    }

    private static IQueryable<ProjectEntity> IncludeDetails(IQueryable<ProjectEntity> query) =>
        query
            .Include(p => p.PatternEntity)
            .ThenInclude(p => p!.Documents)
            .Include(p => p.Files)
            .Include(p => p.WoolsForProjects)
            .ThenInclude(w => w.WoolEntity);

    private async Task<bool> AllWoolsExistAsync(IReadOnlyCollection<int> woolIds)
    {
        if (woolIds.Count == 0)
            return true;

        var existingCount = await context.Wools.CountAsync(w => woolIds.Contains(w.WoolId));
        return existingCount == woolIds.Count;
    }

    private static void SyncWools(ProjectEntity entity, IReadOnlyCollection<int> woolIds)
    {
        var selected = woolIds.ToHashSet();
        var removed = entity.WoolsForProjects
            .Where(w => !selected.Contains(w.WoolId))
            .ToList();

        foreach (var usage in removed)
            entity.WoolsForProjects.Remove(usage);

        var existing = entity.WoolsForProjects.Select(w => w.WoolId).ToHashSet();
        foreach (var woolId in selected.Where(woolId => !existing.Contains(woolId)))
            entity.WoolsForProjects.Add(new WoolsForProjectEntity { WoolId = woolId, StockUsed = 0, StockAlreadyUsed = 0 });
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();


    private Project ApplyFileMetadata(Project project) =>
        new()
        {
            ProjectId = project.ProjectId,
            Name = project.Name,
            Status = project.Status,
            Note = project.Note,
            BeginDate = project.BeginDate,
            EndDate = project.EndDate,
            Pattern = project.Pattern,
            Wools = project.Wools,
            Files = project.Files.Select(ApplyFileMetadata).ToList(),
            PatternProgress = project.PatternProgress
        };

    private Document ApplyFileMetadata(Document document)
    {
        var filePath = pathManager.GetDocumentStoragePath(document.Id);
        if (!File.Exists(filePath))
        {
            return new Document
            {
                Id = document.Id,
                Nickname = document.Nickname,
                Type = "Inconnu",
                SizeBytes = 0,
                StoragePath = null,
                PatternId = document.PatternId,
                ProjectId = document.ProjectId,
            };
        }

        var info = new FileInfo(filePath);
        return new Document
        {
            Id = document.Id,
            Nickname = document.Nickname,
            Type = DocumentMetadataBackfill.GetDocumentType(filePath),
            SizeBytes = info.Length,
            StoragePath = filePath,
            PatternId = document.PatternId,
            ProjectId = document.ProjectId,
        };
    }
}
