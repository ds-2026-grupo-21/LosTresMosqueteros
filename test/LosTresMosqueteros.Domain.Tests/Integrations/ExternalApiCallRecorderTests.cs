using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Xunit;

namespace LosTresMosqueteros.Integrations;

public class ExternalApiCallRecorderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 23, 59, 0, TimeSpan.FromHours(-3));

    private readonly IRepository<ExternalApiCall, Guid> _calls = Substitute.For<IRepository<ExternalApiCall, Guid>>();
    private readonly IUnitOfWorkManager _unitOfWorkManager = Substitute.For<IUnitOfWorkManager>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ILogger<ExternalApiCallRecorder> _logger = Substitute.For<ILogger<ExternalApiCallRecorder>>();
    private readonly ExternalApiCallRecorder _recorder;

    public ExternalApiCallRecorderTests()
    {
        var clock = Substitute.For<IClock>();
        clock.Now.Returns(Now.LocalDateTime);
        _unitOfWorkManager.Begin(Arg.Any<AbpUnitOfWorkOptions>(), Arg.Any<bool>()).Returns(_unitOfWork);
        _recorder = new ExternalApiCallRecorder(_calls, _unitOfWorkManager, clock, SimpleGuidGenerator.Instance, _logger);
    }

    [Theory]
    [InlineData(-1L, 0)]
    [InlineData(125L, 125)]
    [InlineData(long.MaxValue, int.MaxValue)]
    public async Task Guarda_el_resultado_en_utc_y_limita_la_duracion_en_una_unidad_de_trabajo_propia(
        long measuredDuration, int storedDuration)
    {
        ExternalApiCall? saved = null;
        _calls.InsertAsync(Arg.Do<ExternalApiCall>(call => saved = call), false, Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ExternalApiCall>());

        await _recorder.RecordAsync(ExternalApiOperation.TextSearch, ExternalApiOutcome.RateLimited, measuredDuration);

        saved.ShouldNotBeNull();
        saved.Id.ShouldNotBe(Guid.Empty);
        saved.Operation.ShouldBe(ExternalApiOperation.TextSearch);
        saved.Outcome.ShouldBe(ExternalApiOutcome.RateLimited);
        saved.DurationMs.ShouldBe(storedDuration);
        saved.OccurredAt.ShouldBe(Now.UtcDateTime);
        saved.OccurredAt.Kind.ShouldBe(DateTimeKind.Utc);
        _unitOfWorkManager.Received(1).Begin(Arg.Is<AbpUnitOfWorkOptions>(options => !options.IsTransactional), true);
        await _unitOfWork.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
        _unitOfWork.Received(1).Dispose();
        _logger.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Un_error_al_guardar_no_se_propaga_ni_expone_el_detalle_en_el_log()
    {
        const string sensitiveDetail = "nota=marca-privada; token=marca-token; respuesta=marca-proveedor";
        _calls.InsertAsync(Arg.Any<ExternalApiCall>(), false, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ExternalApiCall>(new InvalidOperationException(sensitiveDetail)));

        await _recorder.RecordAsync(ExternalApiOperation.BarcodeLookup, ExternalApiOutcome.Error, 50);

        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
        _unitOfWork.Received(1).Dispose();
        var log = _logger.ReceivedCalls().ShouldHaveSingleItem().GetArguments();
        log[0].ShouldBe(LogLevel.Warning);
        log[3].ShouldBeNull();
        var state = log[2].ShouldBeAssignableTo<IEnumerable<KeyValuePair<string, object?>>>();
        var properties = new Dictionary<string, object?>(state);
        properties.ShouldContainKeyAndValue("Operation", ExternalApiOperation.BarcodeLookup);
        properties.ShouldContainKeyAndValue("Outcome", ExternalApiOutcome.Error);
        properties.ShouldContainKeyAndValue("ErrorType", nameof(InvalidOperationException));
        log[2]!.ToString()!.ShouldNotContain("marca-");
    }
}
