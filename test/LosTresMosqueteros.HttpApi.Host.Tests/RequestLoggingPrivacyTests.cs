using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Shouldly;
using Xunit;

namespace LosTresMosqueteros;

public class RequestLoggingPrivacyTests
{
    [Fact]
    public async Task El_log_de_logout_conserva_la_operacion_y_omite_el_valor_privado_de_la_consulta()
    {
        const string marker = "marcador-sintetico-de-logout";
        var settings = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("HostLogSettings.json").Build();
        // Usar los niveles efectivos del host con un destino efímero, sin escribir archivos.
        var levels = new ConfigurationBuilder().AddInMemoryCollection(
            settings.GetSection("Serilog:MinimumLevel").AsEnumerable()).Build();
        var sink = new EventSink();
        using var logger = new LoggerConfiguration().ReadFrom.Configuration(levels)
            .WriteTo.Sink(sink).CreateLogger();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Host.UseSerilog(logger);
        await using var app = builder.Build();
        app.MapGet("/connect/endsession", () => "ok").WithDisplayName("Logout de prueba");
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        using var result = await client.GetAsync("/connect/endsession?id_token_hint=" + marker);
        result.StatusCode.ShouldBe(HttpStatusCode.OK);
        await app.StopAsync();

        sink.Events.Any(e => e.RenderMessage().Contains("Logout de prueba")).ShouldBeTrue();
        sink.Events.Any(e => e.RenderMessage().Contains(marker) ||
            e.Properties.Values.Any(value => value.ToString().Contains(marker))).ShouldBeFalse();
    }

    private sealed class EventSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();
        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
