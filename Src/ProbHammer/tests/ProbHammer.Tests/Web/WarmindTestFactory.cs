using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProbHammer.Core.Domain.Catalogue;

namespace ProbHammer.Tests.Web;

public static class WarmindTestFactory
{
    /// <summary>The app with its ability classifications replaced, so effects can be keyed to Warmind's own text.</summary>
    public static WebApplicationFactory<Program> WithClassifications(this WebApplicationFactory<Program> factory,
        AbilityClassificationCatalogue classifications) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton(classifications))));
}
