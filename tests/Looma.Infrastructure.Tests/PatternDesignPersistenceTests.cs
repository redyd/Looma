// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Request;
using Looma.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Looma.Infrastructure.Tests;

public sealed class PatternDesignPersistenceTests
{
    private static PatternDesign SampleDesign()
    {
        var head = Guid.NewGuid();
        var image = Guid.NewGuid();
        return new PatternDesign
        {
            Description = "Petit ourson",
            Yarn = "Coton 4 fils",
            WoolId = 7,
            Tool = "Crochet 3 mm",
            Gauge = new Gauge(20, 22),
            ImageIds = [image],
            SchematicPartIds = [head],
            Parts =
            [
                new DesignPart(head, "Tête", Construction.Round, 0,
                [
                    new DesignRow(Guid.NewGuid(), "6 ms"),
                    new DesignRow(Guid.NewGuid(), "(1 ms, aug ms) x6", 2, "B", "Rembourrer")
                ], [image])
            ]
        };
    }

    [Fact]
    public async Task UpdateDesignAsync_round_trips_through_a_new_context()
    {
        using var fixture = new RepositoryTestFixture();
        var pattern = await fixture.AddPatternAsync();
        var design = SampleDesign();

        await using (var context = fixture.CreateContext())
        {
            var saved = await new PatternRepository(context, fixture.Paths).UpdateDesignAsync(pattern.PatternId, design);
            saved.Succeeded.Should().BeTrue(saved.Error);
            saved.Value!.Design.Should().BeEquivalentTo(design);
        }

        await using (var context = fixture.CreateContext())
        {
            var repository = new PatternRepository(context, fixture.Paths);
            (await repository.GetByIdAsync(pattern.PatternId)).Value!.Design.Should().BeEquivalentTo(design);
            (await repository.GetAllAsync()).Value!.Single().Design.Should().BeEquivalentTo(design);
        }
    }

    [Fact]
    public async Task UpdateDesignAsync_null_removes_design_and_regular_update_keeps_it()
    {
        using var fixture = new RepositoryTestFixture();
        var pattern = await fixture.AddPatternAsync();
        await using var context = fixture.CreateContext();
        var repository = new PatternRepository(context, fixture.Paths);
        await repository.UpdateDesignAsync(pattern.PatternId, SampleDesign());

        var updated = await repository.UpdateAsync(new UpdatePatternRequest(pattern.PatternId, "Renamed", null, null, PatternType.Crochet, true));
        updated.Value!.Design.Should().NotBeNull();

        (await repository.UpdateDesignAsync(pattern.PatternId, null)).Value!.Design.Should().BeNull();
        (await repository.UpdateDesignAsync(999, null)).Status.Should().Be(ResultStatus.NotFound);
    }

    [Fact]
    public async Task Design_from_a_newer_version_is_reported_instead_of_being_overwritten()
    {
        using var fixture = new RepositoryTestFixture();
        var pattern = await fixture.AddPatternAsync();
        await using var context = fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE Patterns SET Design = {0} WHERE PatternId = {1}", "{\"version\":99,\"design\":{}}", pattern.PatternId);

        (await new PatternRepository(context, fixture.Paths).GetByIdAsync(pattern.PatternId)).Failed.Should().BeTrue();
    }

    [Fact]
    public async Task Project_pattern_progress_is_stored_per_part_and_reset_when_the_pattern_changes()
    {
        using var fixture = new RepositoryTestFixture();
        var pattern = await fixture.AddPatternAsync();
        var other = await fixture.AddPatternAsync("Other");
        var project = await fixture.AddProjectAsync(pattern.PatternId);
        var (head, ear) = (Guid.NewGuid(), Guid.NewGuid());

        await using (var context = fixture.CreateContext())
        {
            var repository = new ProjectRepository(context, fixture.Paths);
            (await repository.UpdatePatternProgressAsync(project.ProjectId, head, 6)).Succeeded.Should().BeTrue();
            (await repository.UpdatePatternProgressAsync(project.ProjectId, ear, 2)).Succeeded.Should().BeTrue();
            (await repository.UpdatePatternProgressAsync(project.ProjectId, head, 7)).Succeeded.Should().BeTrue();
            (await repository.UpdatePatternProgressAsync(999, head, 1)).Status.Should().Be(ResultStatus.NotFound);
        }

        await using (var context = fixture.CreateContext())
        {
            var repository = new ProjectRepository(context, fixture.Paths);
            (await repository.GetByIdAsync(project.ProjectId)).Value!.PatternProgress
                .Should().BeEquivalentTo(new Dictionary<Guid, int> { [head] = 7, [ear] = 2 });

            var sameName = await repository.UpdateAsync(new UpdateProjectRequest(project.ProjectId, "Project", Status.InProgress, null, null, null, pattern.PatternId, []));
            sameName.Value!.PatternProgress.Should().HaveCount(2, "keeping the same pattern keeps the progress");

            var switched = await repository.UpdateAsync(new UpdateProjectRequest(project.ProjectId, "Project", Status.InProgress, null, null, null, other.PatternId, []));
            switched.Value!.PatternProgress.Should().BeEmpty();
        }
    }
}

/// <summary>Une base d'avant le designer est migrée sans perte : patrons et projets sans design ni progression.</summary>
public sealed class PatternDesignerMigrationTests : IDisposable
{
    private const string PreviousMigration = "20260926194545_TrackedWoolHistorySnapshots";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "looma-migration-tests", Guid.NewGuid().ToString("N"));

    public PatternDesignerMigrationTests() => Directory.CreateDirectory(_root);

    [Fact]
    public async Task Migration_keeps_existing_patterns_and_projects()
    {
        await using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PreviousMigration);
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO Patterns (PatternId, Name, IsPersonal, Type) VALUES (1, 'Bonnet', 0, 'Tricot');
                INSERT INTO Projects (ProjectId, Name, Status, PatternId) VALUES (1, 'Bonnet rouge', 1, 1);
                """);
        }

        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync();
            var project = (await new ProjectRepository(context, new Storage.AppPaths(_root)).GetByIdAsync(1)).Value!;
            project.Name.Should().Be("Bonnet rouge");
            project.PatternProgress.Should().BeEmpty();
            project.Pattern!.Name.Should().Be("Bonnet");
            project.Pattern.Design.Should().BeNull();
        }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private LoomaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<LoomaDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_root, "looma.db")}")
            .Options);
}
