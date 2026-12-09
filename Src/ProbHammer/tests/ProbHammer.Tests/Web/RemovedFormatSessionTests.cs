using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Session;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProbHammer.Tests.Domain.Import.Warmind;
using static ProbHammer.Tests.Web.ImportTestHelper;

namespace ProbHammer.Tests.Web;

public class RemovedFormatSessionTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task ASessionHoldingAGwTextImport_OpensLivePlay_AndLandsOnImportWithNoError()
    {
        var cache = new RecordingCache();
        var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton<IDistributedCache>(cache))));
        var client = app.CreateClient();
        (await ImportAsync(client, WarmindTestData.DecemberTemplarsCode)).EnsureSuccessStatusCode();

        await OverwriteStoredImport(cache, """{"$type":"text","ParsedArmyList":{"Name":"Old list","Faction":"Black Templars","Units":[]}}""");
        var response = await client.GetAsync("/LivePlay", TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/Import");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .Should().NotContain("import-error").And.NotContain("Back to current list");
    }

    private static async Task OverwriteStoredImport(RecordingCache cache, string json)
    {
        var session = new DistributedSession(cache, cache.LastKey!, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(1),
            () => true, NullLoggerFactory.Instance, isNewSessionKey: false);
        await session.LoadAsync(TestContext.Current.CancellationToken);
        session.SetString("ArmyImport", json);
        await session.CommitAsync(TestContext.Current.CancellationToken);
    }

    private sealed class RecordingCache : IDistributedCache
    {
        private readonly MemoryDistributedCache _inner = new(Options.Create(new MemoryDistributedCacheOptions()));

        public string? LastKey { get; private set; }

        public byte[]? Get(string key) => _inner.Get(key);
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => _inner.GetAsync(key, token);
        public void Refresh(string key) => _inner.Refresh(key);
        public Task RefreshAsync(string key, CancellationToken token = default) => _inner.RefreshAsync(key, token);
        public void Remove(string key) => _inner.Remove(key);
        public Task RemoveAsync(string key, CancellationToken token = default) => _inner.RemoveAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            LastKey = key;
            _inner.Set(key, value, options);
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            LastKey = key;
            return _inner.SetAsync(key, value, options, token);
        }
    }
}
