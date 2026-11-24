using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using LosTresMosqueteros.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.AuditLogging;
using Volo.Abp.Auditing;
using Volo.Abp.Timing;
using Volo.Abp.Validation;
using Xunit;

namespace LosTresMosqueteros.Auditing;

public class AuditEntryAppServiceTests
    : LosTresMosqueterosApplicationTestBase<LosTresMosqueterosEntityFrameworkCoreTestModule>
{
    private readonly IAuditEntryAppService _service;
    private static readonly DateTime ReferenceDay = new(2026, 11, 22, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly ReferenceDate = DateOnly.FromDateTime(ReferenceDay);

    public AuditEntryAppServiceTests()
    {
        _service = GetRequiredService<IAuditEntryAppService>();
    }

    [Fact]
    public async Task Pagina_en_orden_descendente_y_solo_devuelve_fecha_operacion_y_resultado()
    {
        await SaveLogAsync(ReferenceDay.AddHours(10), 200, false, "CreateAsync", "UpdateAsync");
        await SaveLogAsync(ReferenceDay.AddHours(9), 500, false, "DeleteAsync");

        var first = await _service.GetListAsync(new GetAuditEntriesInput { ToDate = ReferenceDate, MaxResultCount = 1 });
        var second = await _service.GetListAsync(new GetAuditEntriesInput { ToDate = ReferenceDate, MaxResultCount = 1, SkipCount = 1 });
        var third = await _service.GetListAsync(new GetAuditEntriesInput { ToDate = ReferenceDate, MaxResultCount = 1, SkipCount = 2 });

        first.TotalCount.ShouldBe(3);
        second.TotalCount.ShouldBe(3);
        var firstEntry = first.Items.ShouldHaveSingleItem();
        var secondEntry = second.Items.ShouldHaveSingleItem();
        new[] { firstEntry.Operation, secondEntry.Operation }.Order().ShouldBe(
            new[] { "PantryAppService.CreateAsync", "PantryAppService.UpdateAsync" });
        firstEntry.ExecutionTime.ShouldBe(ReferenceDay.AddHours(10));
        firstEntry.ExecutionTime.Kind.ShouldBe(DateTimeKind.Utc);
        firstEntry.Result.ShouldBe(AuditResult.Success);
        third.Items.ShouldHaveSingleItem().Result.ShouldBe(AuditResult.Failure);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(firstEntry));
        json.RootElement.EnumerateObject().Select(x => x.Name).Order().ShouldBe(
            new[] { "ExecutionTime", "Operation", "Result" });
        json.RootElement.GetRawText().ShouldNotContain("secret-marker");
    }

    [Fact]
    public async Task Combina_fechas_inclusivas_operacion_y_resultado()
    {
        await SaveLogAsync(ReferenceDay, 200, true, "CreateAsync");
        await SaveLogAsync(ReferenceDay.AddDays(1).AddTicks(-1), 403, false, "CreateAsync");
        await SaveLogAsync(ReferenceDay.AddDays(1), 500, false, "CreateAsync");
        await SaveLogAsync(ReferenceDay.AddHours(12), 500, false, "DeleteAsync");
        await SaveLogAsync(ReferenceDay.AddHours(13), 200, false, "CreateAsync");

        var day = DateOnly.FromDateTime(ReferenceDay);
        var response = await _service.GetListAsync(new GetAuditEntriesInput
        {
            FromDate = day, ToDate = day, Operation = "  pantryappservice.create  ", Result = AuditResult.Failure
        });

        response.TotalCount.ShouldBe(2);
        response.Items.Select(x => x.ExecutionTime).ShouldBe(
            new[] { ReferenceDay.AddDays(1).AddTicks(-1), ReferenceDay });
    }

    [Fact]
    public async Task Distingue_sin_resultado_de_sin_coincidencias()
    {
        await SaveLogAsync(ReferenceDay, null, false, "CreateAsync");

        var unknown = await _service.GetListAsync(new GetAuditEntriesInput { ToDate = ReferenceDate, Result = AuditResult.Unknown });
        unknown.Items.ShouldHaveSingleItem().Result.ShouldBe(AuditResult.Unknown);

        var noMatches = await _service.GetListAsync(new GetAuditEntriesInput { ToDate = ReferenceDate, Result = AuditResult.Success });
        noMatches.TotalCount.ShouldBe(0);
        noMatches.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Valida_fechas_resultado_y_paginacion()
    {
        await Should.ThrowAsync<AbpValidationException>(() => _service.GetListAsync(new GetAuditEntriesInput
        {
            FromDate = DateOnly.FromDateTime(ReferenceDay),
            ToDate = DateOnly.FromDateTime(ReferenceDay.AddDays(-1))
        }));
        await Should.ThrowAsync<AbpValidationException>(() =>
            _service.GetListAsync(new GetAuditEntriesInput { Result = (AuditResult)99 }));
        await Should.ThrowAsync<AbpValidationException>(() =>
            _service.GetListAsync(new GetAuditEntriesInput { SkipCount = -1, MaxResultCount = int.MaxValue }));
    }

    [Fact]
    public async Task Usa_siete_dias_por_defecto_y_acepta_hasta_noventa()
    {
        var today = DateOnly.FromDateTime(GetRequiredService<IClock>().Now.ToUniversalTime());
        await SaveLogAsync(today.AddDays(-6).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 200, false, "CreateAsync");
        await SaveLogAsync(today.AddDays(-7).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 200, false, "DeleteAsync");

        var recent = await _service.GetListAsync(new GetAuditEntriesInput());
        recent.Items.ShouldHaveSingleItem().Operation.ShouldBe("PantryAppService.CreateAsync");

        var wider = await _service.GetListAsync(new GetAuditEntriesInput { FromDate = today.AddDays(-89), ToDate = today });
        wider.TotalCount.ShouldBe(2);
        await Should.ThrowAsync<AbpValidationException>(() =>
            _service.GetListAsync(new GetAuditEntriesInput { FromDate = today.AddDays(-90), ToDate = today }));
        await Should.ThrowAsync<AbpValidationException>(() =>
            _service.GetListAsync(new GetAuditEntriesInput { FromDate = today.AddDays(-90) }));
    }

    private async Task SaveLogAsync(DateTime time, int? status, bool hasException, params string[] methods)
    {
        var storedTime = GetRequiredService<IClock>().Kind == DateTimeKind.Utc ? time : time.ToLocalTime();
        var auditInfo = new AuditLogInfo
        {
            ExecutionTime = storedTime,
            HttpStatusCode = status,
            Url = "/api/example?token=secret-marker"
        };

        foreach (var method in methods)
        {
            auditInfo.Actions.Add(new AuditLogActionInfo
            {
                ExecutionTime = storedTime,
                ServiceName = "LosTresMosqueteros.Pantry.PantryAppService",
                MethodName = method,
                Parameters = """{"privateNote":"secret-marker"}"""
            });
        }

        if (hasException)
        {
            auditInfo.Exceptions.Add(new InvalidOperationException("secret-marker"));
        }

        var log = await GetRequiredService<IAuditLogInfoToAuditLogConverter>().ConvertAsync(auditInfo);
        await WithUnitOfWorkAsync(() => GetRequiredService<IAuditLogRepository>().InsertAsync(log));
    }
}
