using System;
using System.Linq;
using LosTresMosqueteros.Permissions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LosTresMosqueteros.HealthChecks;

public static class HealthChecksBuilderExtensions
{
    private const string MonitoringPermission = LosTresMosqueterosPermissions.Administration.IntegrationMetrics;
    private const string DetailsPath = "/health-details";
    private const string UiPath = "/health-ui";
    private const string ApiPath = "/health-api";

    internal static bool IsMonitoringPath(PathString path) =>
        path.StartsWithSegments(DetailsPath) || path.StartsWithSegments(UiPath) || path.StartsWithSegments(ApiPath);

    public static void AddLosTresMosqueterosHealthChecks(this IServiceCollection services)
    {
        // Add your health checks here
        var healthChecksBuilder = services.AddHealthChecks();
        healthChecksBuilder.AddCheck<LosTresMosqueterosDatabaseCheck>("LosTresMosqueteros DbContext Check", tags: new string[] { "database" });

        services.ConfigureHealthCheckEndpoint("/health-status");

        var configuration = services.GetConfiguration();
        var healthCheckUrl = configuration["App:HealthCheckUrl"];

        if (string.IsNullOrEmpty(healthCheckUrl))
        {
            healthCheckUrl = "/health-status";
        }

        var healthChecksUiBuilder = services.AddHealthChecksUI(settings =>
        {
            settings.AddHealthCheckEndpoint("LosTresMosqueteros Health Status", configuration["App:HealthUiCheckUrl"] ?? healthCheckUrl);
        });

        // Set your HealthCheck UI Storage here
        healthChecksUiBuilder.AddInMemoryStorage();

        services.MapHealthChecksUiEndpoints(options =>
        {
            options.UIPath = UiPath;
            options.ApiPath = ApiPath;
        });
    }

    private static IServiceCollection ConfigureHealthCheckEndpoint(this IServiceCollection services, string path)
    {
        services.Configure<AbpEndpointRouterOptions>(options =>
        {
            options.EndpointConfigureActions.Add(endpointContext =>
            {
                endpointContext.Endpoints.MapHealthChecks(
                    new PathString(path.EnsureStartsWith('/')),
                    new HealthCheckOptions
                    {
                        Predicate = _ => true,
                        ResponseWriter = (http, report) => http.Response.WriteAsJsonAsync(new
                        {
                            status = report.Status.ToString(),
                            entries = new { }
                        }),
                        AllowCachingResponses = false,
                    });

                endpointContext.Endpoints.MapHealthChecks(DetailsPath, new HealthCheckOptions
                {
                    ResponseWriter = (http, report) => http.Response.WriteAsJsonAsync(new
                    {
                        status = report.Status.ToString(),
                        checks = report.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.Status.ToString())
                    })
                }).RequireAuthorization(MonitoringPermission);
            });
        });

        return services;
    }

    private static IServiceCollection MapHealthChecksUiEndpoints(this IServiceCollection services, Action<global::HealthChecks.UI.Configuration.Options>? setupOption = null)
    {
        services.Configure<AbpEndpointRouterOptions>(routerOptions =>
        {
            routerOptions.EndpointConfigureActions.Add(endpointContext =>
            {
                endpointContext.Endpoints.MapHealthChecksUI(setupOption).RequireAuthorization(MonitoringPermission);
            });
        });

        return services;
    }
}
