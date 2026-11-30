using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Xunit;

namespace LosTresMosqueteros.Integrations;

public class IntegrationMetricsAppServiceUnitTests : IDisposable
{
    private static readonly DateTime NowUtc = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
    private readonly IRepository<ExternalApiCall, Guid> _calls = Substitute.For<IRepository<ExternalApiCall, Guid>>();
    private readonly ServiceProvider _provider;
    private readonly IntegrationMetricsAppService _service;

    public IntegrationMetricsAppServiceUnitTests()
    {
        var clock = Substitute.For<IClock>();
        clock.Now.Returns(NowUtc);
        _provider = new ServiceCollection()
            .AddSingleton(clock)
            .AddSingleton<IAsyncQueryableExecuter, AsyncQueryableExecuter>()
            .BuildServiceProvider();

        _service = new IntegrationMetricsAppService(_calls)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(_provider)
        };
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task Calcula_totales_y_duraciones_por_operacion_dentro_del_periodo()
    {
        var start = NowUtc.AddDays(-7);
        const ExternalApiOperation barcode = ExternalApiOperation.BarcodeLookup;
        const ExternalApiOperation search = ExternalApiOperation.TextSearch;
        _calls.GetQueryableAsync().Returns(new[]
        {
            Call(barcode, ExternalApiOutcome.Found, 110, start),
            Call(barcode, ExternalApiOutcome.NotFound, 90, start.AddHours(1)),
            Call(barcode, ExternalApiOutcome.RateLimited, 200, NowUtc),
            Call(search, ExternalApiOutcome.Unavailable, 125, NowUtc.AddMinutes(-3)),
            Call(search, ExternalApiOutcome.Error, 500, NowUtc.AddMinutes(-1)),
            Call(barcode, ExternalApiOutcome.Error, 1000, start.AddTicks(-1)),
            Call(search, ExternalApiOutcome.Found, 1000, NowUtc.AddTicks(1))
        }.AsQueryable());

        var result = await _service.GetAsync(new GetIntegrationMetricsInput { Days = 7 });

        result.From.ShouldBe(start);
        result.To.ShouldBe(NowUtc);
        result.Days.ShouldBe(7);
        result.TotalCalls.ShouldBe(5);
        result.Operations.Count.ShouldBe(2);

        var lookup = result.Operations.Single(x => x.Operation == barcode);
        lookup.TotalCalls.ShouldBe(3);
        lookup.Found.ShouldBe(1);
        lookup.NotFound.ShouldBe(1);
        lookup.RateLimited.ShouldBe(1);
        lookup.Unavailable.ShouldBe(0);
        lookup.Errors.ShouldBe(0);
        lookup.FailureRatePercent.ShouldBe(33.33);
        lookup.AverageDurationMs.ShouldBe(133.3);
        lookup.MaxDurationMs.ShouldBe(200);
        lookup.LastCallAt.ShouldBe(NowUtc);
        lookup.LastCallAt!.Value.Kind.ShouldBe(DateTimeKind.Utc);

        var text = result.Operations.Single(x => x.Operation == search);
        text.TotalCalls.ShouldBe(2);
        text.Found.ShouldBe(0);
        text.NotFound.ShouldBe(0);
        text.RateLimited.ShouldBe(0);
        text.Unavailable.ShouldBe(1);
        text.Errors.ShouldBe(1);
        text.FailureRatePercent.ShouldBe(100);
        text.AverageDurationMs.ShouldBe(312.5);
        text.MaxDurationMs.ShouldBe(500);
        text.LastCallAt.ShouldBe(NowUtc.AddMinutes(-1));
    }

    [Fact]
    public async Task Sin_actividad_conserva_ambas_operaciones_con_totales_en_cero_y_sin_alertas()
    {
        _calls.GetQueryableAsync().Returns(Enumerable.Empty<ExternalApiCall>().AsQueryable());

        var result = await _service.GetAsync(new GetIntegrationMetricsInput());

        result.TotalCalls.ShouldBe(0);
        result.Operations.Select(x => x.Operation).ShouldBe(Enum.GetValues<ExternalApiOperation>());
        result.Operations.ShouldAllBe(x => x.TotalCalls == 0 && x.Found == 0 && x.NotFound == 0 &&
            x.RateLimited == 0 && x.Unavailable == 0 && x.Errors == 0 && x.FailureRatePercent == 0 &&
            !x.HighFailureRate && x.AverageDurationMs == null && x.MaxDurationMs == null && x.LastCallAt == null);
    }

    [Theory]
    [InlineData(399, 19.95, false)]
    [InlineData(400, 20.0, true)]
    public async Task La_alerta_se_activa_al_alcanzar_el_veinte_por_ciento(
        int failures, double expectedRate, bool expectedAlert)
    {
        const ExternalApiOperation operation = ExternalApiOperation.BarcodeLookup;
        var calls = Enumerable.Range(0, 2000).Select(index => Call(operation,
            index < failures ? ExternalApiOutcome.Unavailable : ExternalApiOutcome.Found, 100, NowUtc));
        _calls.GetQueryableAsync().Returns(calls.ToArray().AsQueryable());

        var result = await _service.GetAsync(new GetIntegrationMetricsInput());

        var lookup = result.Operations.Single(x => x.Operation == operation);
        lookup.TotalCalls.ShouldBe(2000);
        lookup.Unavailable.ShouldBe(failures);
        lookup.FailureRatePercent.ShouldBe(expectedRate);
        lookup.HighFailureRate.ShouldBe(expectedAlert);
    }

    private static ExternalApiCall Call(
        ExternalApiOperation operation, ExternalApiOutcome outcome, int duration, DateTime occurredAt) =>
        new(Guid.NewGuid(), operation, outcome, duration, occurredAt);
}
