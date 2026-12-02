// Copyright (c) 2026 SOEUR Timëo. All rights reserved.
// This file is part of Looma, licensed under the AGPL-3.0.
// See LICENSE in the project root for full license text.

using Looma.Infrastructure;
using Looma.Infrastructure.Storage;
using Looma.Presentation.ViewModels.Sections.Patterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Looma.App.Tests.Startup;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Pattern_designer_resolves_with_all_its_services()
    {
        var services = new ServiceCollection();
        services.AddPresentation();
        services.AddInfrastructure();
        services.AddDomain([]);
        services.AddSingleton(new AppPaths(Path.GetTempPath()));
        services.AddDbContext<LoomaDbContext>(o => o.UseSqlite("Data Source=:memory:"));
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<PatternDesignerViewModel>().Should().NotBeNull();
    }
}
