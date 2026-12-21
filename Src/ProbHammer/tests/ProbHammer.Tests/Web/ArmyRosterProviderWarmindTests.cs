using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ProbHammer.Core.Domain.Import;
using ProbHammer.Core.Domain.Roster;
using ProbHammer.Tests.Domain.Import.Warmind;
using ProbHammer.Web.Services;

namespace ProbHammer.Tests.Web;

public class ArmyRosterProviderWarmindTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void AStoredShareCode_BuildsTheRosterAndItsGlossary()
    {
        var provider = factory.Services.GetRequiredService<IArmyRosterProvider>();

        var result = provider.Build(new WarmindArmyImport(WarmindTestData.DecemberTemplarsCode));

        result.Roster.Units.OfType<AttachedUnit>().Should().HaveCount(3);
        result.Roster.PointsSpent.Should().Be(1535);
        result.Glossary.TryResolve("Faith-Fuelled Resolve").Should().NotBeNull();
        result.Glossary.TryResolve("SUSTAINED HITS 1").Should().NotBeNull();
    }
}
