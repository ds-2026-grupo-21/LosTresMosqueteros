using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using LosTresMosqueteros.EntityFrameworkCore;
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
using NSubstitute;
using Shouldly;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace LosTresMosqueteros.Auditing;

public class AuditEntryHttpTests
{
    [Fact]
    public async Task El_endpoint_responde_401_403_y_200_segun_la_sesion_y_el_permiso()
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
        await builder.AddApplicationAsync<AuditEntryHttpTestModule>();

        await using var app = builder.Build();
        await app.InitializeApplicationAsync();
        app.UseRouting();
        app.UseAuthentication();
        // Este encabezado simula la identidad solo dentro del host de pruebas.
        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.TryGetValue("X-Test-Role", out var role))
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(AbpClaimTypes.Role, role.ToString()) }, "Test"));
            }

            await next(context);
        });
        app.UseUnitOfWork();
        app.UseAuthorization();
        app.UseConfiguredEndpoints();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(address)
        };
        const string route = "/api/app/audit-entry?fromDate=2026-11-22&toDate=2026-11-22&result=0&maxResultCount=10";

        using var anonymous = await client.GetAsync(route);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        using var forbidden = await client.GetAsync(route);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "admin");
        using var authorized = await client.GetAsync(route);
        authorized.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await authorized.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("totalCount").GetInt64().ShouldBe(0);
        json.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }
}

[DependsOn(typeof(AbpAspNetCoreMvcModule), typeof(LosTresMosqueterosEntityFrameworkCoreTestModule))]
public class AuditEntryHttpTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpAspNetCoreMvcOptions>(options =>
            options.ConventionalControllers.Create(typeof(AuditEntryAppService).Assembly, settings =>
                settings.TypePredicate = type => type == typeof(AuditEntryAppService)));

        // Restaurar los servicios reales que el módulo base reemplaza para las pruebas de aplicación.
        context.Services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        context.Services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        context.Services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        context.Services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
    }
}
