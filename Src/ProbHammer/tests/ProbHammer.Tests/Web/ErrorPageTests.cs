using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ProbHammer.Tests.Domain.Import.Warmind;
using ProbHammer.Web.Services;
using static ProbHammer.Tests.Web.ImportTestHelper;

namespace ProbHammer.Tests.Web;

public class ErrorPageTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task AnUnexpectedImportFailure_InProduction_ShowsTheErrorPage_NotABlankResponse()
    {
        var links = new Mock<IWarmindListLinkClient>();
        links.Setup(l => l.ResolveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Link client exploded"));
        var client = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureTestServices(services => services.AddSingleton(links.Object));
        }).CreateClient();

        var response = await ImportAsync(client, "https://warmind.online/l/YV99UC46Y2");

        ((int)response.StatusCode).Should().Be(500);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.Should().Contain("Something went wrong").And.Contain("Link client exploded").And.Contain("Reference");
    }

    [Fact]
    public async Task ImportingAListWithAnUnknownDetachment_ReportsItOnTheImportPage()
    {
        var client = factory.CreateClient();
        var code = WarmindTestData.Encode("""{"f":"black-templars","e":"11e","l":1000,"d":["Gladius Strike Force"],"u":[]}""");

        var response = await ImportAsync(client, code);

        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.Should().Contain("import-error").And.Contain("Gladius Strike Force");
    }
}
