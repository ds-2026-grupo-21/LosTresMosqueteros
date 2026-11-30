using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using LosTresMosqueteros.Auditing;
using LosTresMosqueteros.EntityFrameworkCore;
using LosTresMosqueteros.Integrations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace LosTresMosqueteros.Administration;

public class AdministrativeEndpointsHttpTests
{
    [Theory]
    [InlineData("/api/app/audit-entry?fromDate=2026-11-22&toDate=2026-11-22&result=0&maxResultCount=10",
        "totalCount", "items", 0)]
    [InlineData("/api/app/integration-metrics?days=7", "totalCalls", "operations", 2)]
    public async Task El_endpoint_responde_401_403_y_200_segun_la_sesion_y_el_permiso(
        string route, string totalProperty, string collectionProperty, int collectionCount)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Host.UseAutofac();
        builder.Logging.ClearProviders().AddConsole().SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddDataProtection();
        var keys = Substitute.For<IXmlRepository>();
        keys.GetAllElements().Returns(Array.Empty<XElement>());
        builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = keys);
        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme);
        LosTresMosqueterosHttpApiHostModule.ConfigureApiCookieResponses(builder.Services);
        await builder.AddApplicationAsync<AdministrativeEndpointsHttpTestModule>();

        await using var app = builder.Build();
        await app.InitializeApplicationAsync();
        app.UseRouting();
        app.UseAuthentication();
        app.UseUnitOfWork();
        app.UseAuthorization();
        app.UseConfiguredEndpoints();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new Uri(address)
        };

        using var anonymous = await client.GetAsync(route);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var scheme = IdentityConstants.ApplicationScheme;
        var cookieOptions = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        using var userRequest = CreateSessionRequest(route, "user", cookieOptions);
        using var forbidden = await client.SendAsync(userRequest);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var adminRequest = CreateSessionRequest(route, "admin", cookieOptions);
        using var authorized = await client.SendAsync(adminRequest);
        authorized.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await authorized.Content.ReadAsStringAsync());
        json.RootElement.GetProperty(totalProperty).GetInt64().ShouldBe(0);
        json.RootElement.GetProperty(collectionProperty).GetArrayLength().ShouldBe(collectionCount);
    }

    private static HttpRequestMessage CreateSessionRequest(string route, string role, CookieAuthenticationOptions options)
    {
        // La cookie se firma con las claves efímeras del host de pruebas.
        var scheme = IdentityConstants.ApplicationScheme;
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(AbpClaimTypes.UserId, Guid.NewGuid().ToString()), new Claim(AbpClaimTypes.Role, role)], scheme));
        var ticket = new AuthenticationTicket(principal, new AuthenticationProperties(), scheme);
        var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return request;
    }
}

[DependsOn(typeof(AbpAspNetCoreMvcModule), typeof(LosTresMosqueterosEntityFrameworkCoreTestModule))]
public class AdministrativeEndpointsHttpTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpAspNetCoreMvcOptions>(options =>
            options.ConventionalControllers.Create(typeof(AuditEntryAppService).Assembly, settings =>
                settings.TypePredicate = type =>
                    type == typeof(AuditEntryAppService) || type == typeof(IntegrationMetricsAppService)));

        // Restaurar los servicios reales que el módulo base reemplaza para las pruebas de aplicación.
        context.Services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        context.Services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        context.Services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        context.Services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
    }
}
