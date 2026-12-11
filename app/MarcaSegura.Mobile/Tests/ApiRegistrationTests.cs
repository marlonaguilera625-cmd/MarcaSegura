using Asistencia.Application;
using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace MarcaSegura.Mobile.Tests;

public sealed class ApiRegistrationTests
{
    [Fact]
    public void FactoryPreservesCentralAddressAndTimeout()
    {
        using var provider = Services(new SessionState(new MemoryStorage())).BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ApiClient));

        Assert.Equal(ApiConfiguration.BaseAddress, client.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(20), client.Timeout);
        Assert.NotNull(provider.GetRequiredService<ApiClient>());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    public async Task FactoryPipelineSendsBearerAndOnlyUnauthorizedEndsSession(HttpStatusCode status, bool closes)
    {
        var state = new SessionState(new MemoryStorage());
        var profile = new PerfilResponse(1, "synthetic", "Synthetic", Rol.Empleado, null);
        await state.SaveAsync(new Session(new LoginResponse("synthetic-test-bearer", DateTimeOffset.UtcNow.AddHours(1), Rol.Empleado), profile));
        var handler = new StubHandler(status);
        var services = Services(state);
        services.AddHttpClient(nameof(ApiClient)).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var error = await Assert.ThrowsAsync<ApiException>(
            () => provider.GetRequiredService<ApiClient>().ProfileAsync("synthetic-test-bearer"));

        Assert.Equal(status, error.Status);
        Assert.Equal("Bearer", handler.Scheme);
        Assert.Equal("synthetic-test-bearer", handler.Bearer);
        Assert.Equal(new Uri(ApiConfiguration.BaseAddress, "api/auth/me"), handler.Uri);
        Assert.Equal(closes, state.Current is null);
        Assert.Equal(closes, await state.ReadAsync() is null);
    }

    private static IServiceCollection Services(SessionState session)
    {
        var services = new ServiceCollection();
        services.AddSingleton(session);
        services.AddAttendanceApi();
        return services;
    }

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public string? Scheme { get; private set; }
        public string? Bearer { get; private set; }
        public Uri? Uri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Scheme = request.Headers.Authorization?.Scheme;
            Bearer = request.Headers.Authorization?.Parameter;
            Uri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = JsonContent.Create(new { title = "Respuesta sintética" })
            });
        }
    }

    private sealed class MemoryStorage : ISecureStorage
    {
        private readonly Dictionary<string, string> data = [];

        public Task<string?> GetAsync(string key) => Task.FromResult(data.GetValueOrDefault(key));

        public Task SetAsync(string key, string value)
        {
            data[key] = value;
            return Task.CompletedTask;
        }

        public bool Remove(string key) => data.Remove(key);

        public void RemoveAll() => data.Clear();
    }
}
