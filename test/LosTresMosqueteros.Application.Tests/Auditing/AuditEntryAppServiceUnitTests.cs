using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp.AuditLogging;
using Volo.Abp.Auditing;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Volo.Abp.Validation;
using Xunit;

namespace LosTresMosqueteros.Auditing;

public class AuditEntryAppServiceUnitTests : IDisposable
{
    private static readonly DateTime MidnightUtc = new(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly TodayUtc = DateOnly.FromDateTime(MidnightUtc);
    private const string PrivateNote = "Nota privada de prueba";

    private readonly IAuditLogRepository _auditLogs = Substitute.For<IAuditLogRepository>();
    private readonly ServiceProvider _provider;
    private readonly AuditEntryAppService _service;

    public AuditEntryAppServiceUnitTests()
    {
        var clock = Substitute.For<IClock>();
        clock.Now.Returns(MidnightUtc.AddMinutes(2));
        clock.Kind.Returns(DateTimeKind.Utc);
        _provider = new ServiceCollection()
            .AddSingleton(clock)
            .AddLogging()
            .AddLocalization()
            .AddSingleton<IAsyncQueryableExecuter, AsyncQueryableExecuter>()
            .BuildServiceProvider();

        _service = new AuditEntryAppService(_auditLogs)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(_provider)
        };
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task Sin_fechas_incluye_siete_dias_utc_y_excluye_las_operaciones_fuera_del_rango()
    {
        var firstIncluded = MidnightUtc.AddDays(-6);
        var beforeMidnight = MidnightUtc.AddTicks(-1);
        SetEntries(
            firstIncluded.AddTicks(-1), firstIncluded, beforeMidnight, MidnightUtc, MidnightUtc.AddDays(1));

        var result = await _service.GetListAsync(new GetAuditEntriesInput());

        result.TotalCount.ShouldBe(3);
        result.Items.Select(x => x.ExecutionTime).ShouldBe(new[] { MidnightUtc, beforeMidnight, firstIncluded });
        result.Items.ShouldAllBe(x => x.ExecutionTime.Kind == DateTimeKind.Utc);
    }

    [Fact]
    public async Task Acepta_noventa_dias_inclusivos_y_rechaza_noventa_y_uno()
    {
        var firstIncluded = MidnightUtc.AddDays(-89);
        SetEntries(firstIncluded.AddTicks(-1), firstIncluded, MidnightUtc);

        var result = await _service.GetListAsync(new GetAuditEntriesInput
        {
            FromDate = TodayUtc.AddDays(-89),
            ToDate = TodayUtc
        });

        result.TotalCount.ShouldBe(2);
        result.Items.Select(x => x.ExecutionTime).ShouldBe(new[] { MidnightUtc, firstIncluded });
        await Should.ThrowAsync<AbpValidationException>(() => _service.GetListAsync(new GetAuditEntriesInput
        {
            FromDate = TodayUtc.AddDays(-90),
            ToDate = TodayUtc
        }));
    }

    [Fact]
    public async Task La_respuesta_de_una_edicion_no_expone_la_nota_privada()
    {
        SetEntries(MidnightUtc.AddMinutes(1));

        var result = await _service.GetListAsync(new GetAuditEntriesInput { Operation = "  pantryappservice.update " });

        result.TotalCount.ShouldBe(1);
        var entry = result.Items.ShouldHaveSingleItem();
        entry.Operation.ShouldBe("PantryAppService.UpdateAsync");
        entry.Result.ShouldBe(AuditResult.Success);
        var json = JsonSerializer.SerializeToElement(entry);
        json.EnumerateObject().Select(x => x.Name).Order().ShouldBe(
            new[] { "ExecutionTime", "Operation", "Result" });
        json.GetRawText().ShouldNotContain(PrivateNote);
    }

    private void SetEntries(params DateTime[] executionTimes)
    {
        var logs = executionTimes.Select(CreateLog).ToArray();
        _auditLogs.GetQueryableAsync().Returns(logs.AsQueryable());
    }

    private static AuditLog CreateLog(DateTime executionTime)
    {
        var logId = Guid.NewGuid();
        var action = new AuditLogAction(Guid.NewGuid(), logId, new AuditLogActionInfo
        {
            ExecutionTime = executionTime,
            ServiceName = "LosTresMosqueteros.Pantry.PantryAppService",
            MethodName = "UpdateAsync",
            Parameters = JsonSerializer.Serialize(new { privateNote = PrivateNote })
        });
        return new AuditLog(logId, applicationName: null, tenantId: null, tenantName: null,
            userId: null, userName: null, executionTime, executionDuration: 0, clientIpAddress: null,
            clientName: null, clientId: null, correlationId: null, browserInfo: null, httpMethod: "PUT",
            url: "/api/app/pantry", httpStatusCode: 200, impersonatorUserId: null, impersonatorUserName: null,
            impersonatorTenantId: null, impersonatorTenantName: null, new ExtraPropertyDictionary(),
            entityChanges: [], actions: [action], exceptions: null, comments: null);
    }
}
