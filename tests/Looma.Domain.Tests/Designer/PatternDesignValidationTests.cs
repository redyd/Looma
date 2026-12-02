// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using FluentAssertions;
using Looma.Domain.Core;
using Looma.Domain.Designer;
using Looma.Domain.Entities;
using Looma.Domain.Logging;
using Looma.Domain.Repositories;
using Looma.Domain.Services;
using NSubstitute;

namespace Looma.Domain.Tests.Designer;

public class PatternDesignValidationTests
{
    private static PatternDesign Design(DesignRow row, Gauge? gauge = null, string name = "Tête", int start = 0) => new()
    {
        Gauge = gauge,
        Parts = [new DesignPart(Guid.NewGuid(), name, Construction.Round, start, [row])]
    };

    private static DesignRow Row(int times = 1, string? color = null) => new(Guid.NewGuid(), "6 ms", times, color);

    [Fact]
    public void IsValid_AcceptsEditorValues()
    {
        Design(Row(200, "F"), new Gauge(20, 30)).IsValid().Should().BeTrue();
        new PatternDesign().IsValid().Should().BeTrue();
    }

    [Fact]
    public void IsValid_RejectsOutOfBounds()
    {
        Design(Row(0)).IsValid().Should().BeFalse();
        Design(Row(201)).IsValid().Should().BeFalse();
        Design(Row(color: "Z")).IsValid().Should().BeFalse();
        Design(Row(), new Gauge(0, 10)).IsValid().Should().BeFalse();
        Design(Row(), name: " ").IsValid().Should().BeFalse();
        Design(Row(), start: -1).IsValid().Should().BeFalse();
    }

    [Fact]
    public void SchematicParts_AllByDefaultElseSelectionInPatternOrder()
    {
        var a = new DesignPart(Guid.NewGuid(), "a", Construction.Flat, 1, []);
        var b = new DesignPart(Guid.NewGuid(), "b", Construction.Flat, 1, []);
        var c = new DesignPart(Guid.NewGuid(), "c", Construction.Flat, 1, []);
        var d = new PatternDesign { Parts = [a, b, c] };
        d.SchematicParts().Should().Equal(a, b, c);
        (d with { SchematicPartIds = [c.Id, a.Id] }).SchematicParts().Should().Equal(a, c);
        (d with { SchematicPartIds = [] }).SchematicParts().Should().BeEmpty();
    }

    [Fact]
    public async Task PatternService_RejectsInvalidDesignWithoutWriting()
    {
        var repository = Substitute.For<IPatternRepository>();
        var sut = new PatternService(repository, Substitute.For<IDomainLogger>());

        var result = await sut.UpdateDesignAsync(3, Design(Row(0)));

        result.Failed.Should().BeTrue();
        result.Error.Should().Be("Errors_InvalidPatternDesign");
        await repository.DidNotReceiveWithAnyArgs().UpdateDesignAsync(default, default);
    }

    [Fact]
    public async Task PatternService_WritesValidOrRemovedDesign()
    {
        var repository = Substitute.For<IPatternRepository>();
        repository.UpdateDesignAsync(default, default).ReturnsForAnyArgs(ResultT<Pattern>.NotFound("x"));
        var sut = new PatternService(repository, Substitute.For<IDomainLogger>());
        var design = Design(Row());

        await sut.UpdateDesignAsync(3, design);
        await sut.UpdateDesignAsync(3, null);

        await repository.Received(1).UpdateDesignAsync(3, design);
        await repository.Received(1).UpdateDesignAsync(3, null);
    }

    [Fact]
    public async Task ProjectService_RejectsRowBelowOne()
    {
        var repository = Substitute.For<IProjectRepository>();
        var sut = new ProjectService(repository, Substitute.For<Looma.Domain.IServices.IWoolService>(), Substitute.For<IWoolUsageRepository>());

        (await sut.UpdatePatternProgressAsync(1, Guid.NewGuid(), 0)).Error.Should().Be("Errors_InvalidPatternProgress");
        await repository.DidNotReceiveWithAnyArgs().UpdatePatternProgressAsync(default, default, default);
    }
}
