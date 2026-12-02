// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Domain.Core;
using Looma.Domain.Entities;
using Looma.Domain.IServices;
using Looma.Domain.Logging;
using Looma.Domain.Refresh;
using Looma.Domain.Repositories;
using Looma.Domain.Request;
using Looma.Domain.Localization;

namespace Looma.Domain.Services;

public class ProjectService(
    IProjectRepository repo,
    IWoolService woolService,
    IWoolUsageRepository woolUsageRepository,
    IDomainLogger? logger = null,
    IDataRefreshService? refreshService = null,
    IUnitOfWork? unitOfWork = null)
    : DomainServiceBase(logger), IProjectService
{
    public Task<ResultT<IReadOnlyList<Project>>> GetAllAsync() =>
        ExecuteAsync("Projects.GetAll", repo.GetAllAsync);

    public Task<ResultT<Project>> GetByIdAsync(int id) =>
        ExecuteAsync($"Projects.GetById({id})", () => repo.GetByIdAsync(id));

    public async Task<ResultT<Project>> AddAsync(CreateProjectRequest request)
    {
        var result = await ExecuteAsync("Projects.Add", () => repo.AddAsync(request));
        PublishIfSucceeded(result, RefreshScope.Projects | RefreshScope.Patterns, "Project added.");
        return result;
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var result = await ExecuteAsync($"Projects.Delete({id})", () => repo.DeleteAsync(id));
        PublishIfSucceeded(result, RefreshScope.Projects | RefreshScope.Patterns | RefreshScope.Documents, $"Project {id} deleted.");
        return result;
    }

    public async Task<ResultT<Project>> UpdateAsync(UpdateProjectRequest request)
    {
        var completedProject = false;
        var result = await ExecuteAsync($"Projects.Update({request.Id})", () => unitOfWork is null
            ? ApplyUpdateAsync()
            : unitOfWork.ExecuteAsync(ApplyUpdateAsync));

        var scope = RefreshScope.Projects | RefreshScope.Patterns;
        if (completedProject)
            scope |= RefreshScope.Wools;

        PublishIfSucceeded(result, scope, $"Project {request.Id} updated.");
        return result;

        // Finishing a project deducts stock for every wool then updates the project:
        // all of it must land together or not at all.
        async Task<ResultT<Project>> ApplyUpdateAsync()
        {
            completedProject = false;
            var existing = await repo.GetByIdAsync(request.Id);
            if (existing.Failed || existing.Value is null)
            {
                return ResultT<Project>.NotFound(Localizer.Get("Errors_ProjectNotFoundGeneric"));
            }

            if (request.Status == Status.Finished && existing.Value.Status != Status.Finished)
            {
                var completeResult = await CompleteProjectAsync(request.Id, [.. existing.Value.Wools.Select(w => w.Wool)]);
                if (completeResult.Failed)
                {
                    return ResultT<Project>.Failure(completeResult.Error ?? Localizer.Get("Errors_UnableToFinishProject"));
                }

                completedProject = true;
            }

            return await repo.UpdateAsync(request);
        }
    }

    // Pas de rafraîchissement : la progression n'apparaît dans aucune liste et change à chaque rang suivi.
    public Task<Result> UpdatePatternProgressAsync(int projectId, Guid partId, int row) =>
        row < 1
            ? Task.FromResult(Result.Failure(Localizer.Get("Errors_InvalidPatternProgress")))
            : ExecuteAsync($"Projects.UpdatePatternProgress({projectId})", () => repo.UpdatePatternProgressAsync(projectId, partId, row));

    private async Task<Result> CompleteProjectAsync(int projectId, IEnumerable<Wool> wools)
    {
        Logger.Log(DomainLogLevel.Information, $"Projects.Complete({projectId}) started.");

        foreach (var wool in wools)
        {
            var usageResult = await woolUsageRepository.GetUsageAsync(projectId, wool.Id);
            if (usageResult.Failed)
            {
                Logger.Log(DomainLogLevel.Warning, $"Projects.Complete({projectId}) failed while reading wool usage {wool.Id}.");
                return Result.Failure(usageResult.Error ?? Localizer.Get("Errors_UnableToReadWoolUsage"));
            }

            var usage = usageResult.Value!;
            var remainingToDeduct = Math.Max(0, usage.StockUsed - usage.StockAlreadyUsed);
            if (remainingToDeduct <= 0)
                continue;

            if (wool.Stock < remainingToDeduct)
            {
                Logger.Log(DomainLogLevel.Warning, $"Projects.Complete({projectId}) failed because wool {wool.Id} stock is insufficient.");
                return Result.Failure(Localizer.Format("Errors_InsufficientStockFor", wool.Name));
            }

            var stockResult = await woolService.AddStockAsync(wool.Id, -remainingToDeduct, projectId);
            if (stockResult.Failed)
            {
                Logger.Log(DomainLogLevel.Warning, $"Projects.Complete({projectId}) failed while updating stock for wool {wool.Id}.");
                return Result.Failure(stockResult.Error ?? Localizer.Get("Errors_UnableToUpdateStock"));
            }

            var alreadyUsedResult = await woolUsageRepository.UpdateStockAlreadyUsedAsync(projectId, wool.Id, usage.StockAlreadyUsed + remainingToDeduct);
            if (alreadyUsedResult.Failed)
            {
                Logger.Log(DomainLogLevel.Warning, $"Projects.Complete({projectId}) failed while updating already used stock for wool {wool.Id}.");
                return Result.Failure(alreadyUsedResult.Error ?? Localizer.Get("Errors_UnableToUpdateStock"));
            }
        }

        Logger.Log(DomainLogLevel.Information, $"Projects.Complete({projectId}) completed.");
        return Result.Ok();
    }

    private void PublishIfSucceeded(ResultBase result, RefreshScope scope, string reason)
    {
        if (result.Succeeded)
            refreshService?.RequestRefresh(scope, reason);
    }
}
