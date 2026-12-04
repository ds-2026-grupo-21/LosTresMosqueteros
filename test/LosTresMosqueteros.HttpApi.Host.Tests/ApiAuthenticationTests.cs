using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace LosTresMosqueteros;

public class ApiAuthenticationTests
{
    [Fact]
    public async Task En_produccion_la_pagina_de_error_conserva_el_estado_de_acceso_de_la_api_y_del_monitoreo()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        LosTresMosqueterosHttpApiHostModule.ConfigureProductionErrorPage(app);
        app.MapGet("/api/app/privada", () => Results.StatusCode(StatusCodes.Status401Unauthorized));
        app.MapGet("/api/app/administracion", () => Results.StatusCode(StatusCodes.Status403Forbidden));
        string[] routes = ["/health-details", "/health-api", "/health-ui"];
        foreach (var route in routes)
        {
            app.MapGet(route, () => Results.StatusCode(StatusCodes.Status403Forbidden));
        }
        app.MapGet("/pagina", () => Results.StatusCode(StatusCodes.Status403Forbidden));
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(address)
        };
        (await client.GetAsync("/api/app/privada")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/app/administracion")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        foreach (var route in routes)
        {
            (await client.GetAsync(route)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
        using var web = await client.GetAsync("/pagina");
        web.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        new Uri(client.BaseAddress, web.Headers.Location!).AbsolutePath.ShouldBe("/Error");
    }

    [Fact]
    public async Task Una_peticion_sin_sesion_a_la_api_devuelve_401_y_la_web_conserva_la_redireccion()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme);
        builder.Services.AddAuthorization();
        LosTresMosqueterosHttpApiHostModule.ConfigureApiCookieResponses(builder.Services);

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/api/app/pantry", () => "api").RequireAuthorization();
        app.MapGet("/pagina", () => "web").RequireAuthorization();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(address)
        };
        (await client.GetAsync("/api/app/pantry")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var web = await client.GetAsync("/pagina");
        web.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        web.Headers.Location!.AbsolutePath.ShouldBe("/Account/Login");
    }
}
