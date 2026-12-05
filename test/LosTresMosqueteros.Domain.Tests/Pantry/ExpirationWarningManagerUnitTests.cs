using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Uow;
using Xunit;

namespace LosTresMosqueteros.Pantry;

/// <summary>
/// Pruebas unitarias de RF-13 y RF-15 sobre el servicio de dominio que genera los avisos,
/// con un día UTC fijo y repositorios simulados. La verificación con base de datos
/// sigue en ExpirationWarningManagerTests (proyecto EntityFrameworkCore.Tests).
/// </summary>
public class ExpirationWarningManagerUnitTests : IDisposable
{
    private static readonly DateOnly TodayUtc = new(2026, 11, 25);

    private readonly List<PantryItem> _stock = new();
    private readonly List<ExpirationWarning> _stored = new();
    private readonly IRepository<PantryItem, Guid> _items = Substitute.For<IRepository<PantryItem, Guid>>();
    private readonly IRepository<ExpirationWarning, Guid> _warnings = Substitute.For<IRepository<ExpirationWarning, Guid>>();
    private readonly IUnitOfWorkManager _unitOfWorkManager = Substitute.For<IUnitOfWorkManager>();
    private readonly ServiceProvider _provider;
    private readonly ExpirationWarningManager _manager;

    public ExpirationWarningManagerUnitTests()
    {
        _items.GetListAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => _stock.ToList());
        _items.FindAsync(Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => _stock.SingleOrDefault(x => x.Id == call.Arg<Guid>()));

        _warnings.FindAsync(Arg.Any<Expression<Func<ExpirationWarning, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => _stored.AsQueryable().SingleOrDefault(call.Arg<Expression<Func<ExpirationWarning, bool>>>()));
        _warnings.InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Store(call.Arg<ExpirationWarning>()));
        _warnings.UpdateAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ExpirationWarning>());

        var unitOfWork = Substitute.For<IUnitOfWork>();
        _unitOfWorkManager.Begin(Arg.Any<AbpUnitOfWorkOptions>(), Arg.Any<bool>()).Returns(unitOfWork);

        _provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IGuidGenerator>(SimpleGuidGenerator.Instance)
            .BuildServiceProvider();
        _manager = new ExpirationWarningManager(_items, _warnings, _unitOfWorkManager)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(_provider)
        };
    }

    public void Dispose() => _provider.Dispose();

    [Theory]
    [InlineData(-2, true)]
    [InlineData(0, true)]
    [InlineData(3, true)]   // día límite: se incluye
    [InlineData(4, false)]  // día siguiente al límite: no se avisa
    public async Task Genera_el_aviso_solo_hasta_el_dia_limite(int days, bool expected)
    {
        var item = AddItem(TodayUtc.AddDays(days));

        await _manager.ProcessAsync(TodayUtc);

        if (expected)
        {
            var warning = _stored.ShouldHaveSingleItem();
            warning.PantryItemId.ShouldBe(item.Id);
            warning.Type.ShouldBe(WarningType.Expiration);
            warning.ExpirationDate.ShouldBe(TodayUtc.AddDays(days));
            warning.DaysRemaining.ShouldBe(days);
            warning.IsActive.ShouldBeTrue();
        }
        else
        {
            _stored.ShouldBeEmpty();
            await _warnings.DidNotReceiveWithAnyArgs().InsertAsync(default!, default, default);
        }
    }

    [Fact]
    public async Task Dos_ejecuciones_el_mismo_dia_conservan_un_unico_aviso()
    {
        AddItem(TodayUtc.AddDays(2));

        await _manager.ProcessAsync(TodayUtc);
        var first = _stored.ShouldHaveSingleItem();
        await _manager.ProcessAsync(TodayUtc);

        var warning = _stored.ShouldHaveSingleItem();
        warning.Id.ShouldBe(first.Id);
        warning.DaysRemaining.ShouldBe(2);
        warning.IsActive.ShouldBeTrue();
        await _warnings.Received(1).InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _warnings.Received(1).UpdateAsync(first, Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Al_dia_siguiente_actualiza_los_dias_del_mismo_aviso()
    {
        AddItem(TodayUtc.AddDays(3));

        await _manager.ProcessAsync(TodayUtc);
        var first = _stored.ShouldHaveSingleItem();
        await _manager.ProcessAsync(TodayUtc.AddDays(1));

        var warning = _stored.ShouldHaveSingleItem();
        warning.Id.ShouldBe(first.Id);
        warning.DaysRemaining.ShouldBe(2);
        warning.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Si_la_fecha_pasa_el_limite_el_aviso_se_desactiva_y_conserva_su_identidad()
    {
        var item = AddItem(TodayUtc.AddDays(3));
        await _manager.ProcessAsync(TodayUtc);
        var first = _stored.ShouldHaveSingleItem();

        item.SetExpirationDate(TodayUtc.AddDays(4));
        await _manager.ProcessAsync(TodayUtc);

        var warning = _stored.ShouldHaveSingleItem();
        warning.Id.ShouldBe(first.Id);
        warning.IsActive.ShouldBeFalse();
        warning.ExpirationDate.ShouldBe(TodayUtc.AddDays(4));
        warning.DaysRemaining.ShouldBe(4);

        // Si la fecha vuelve al umbral, se reactiva el mismo aviso.
        item.SetExpirationDate(TodayUtc.AddDays(1));
        await _manager.ProcessAsync(TodayUtc);

        warning = _stored.ShouldHaveSingleItem();
        warning.Id.ShouldBe(first.Id);
        warning.IsActive.ShouldBeTrue();
        warning.DaysRemaining.ShouldBe(1);
        await _warnings.Received(1).InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Un_item_consumido_desactiva_su_aviso()
    {
        var item = AddItem(TodayUtc.AddDays(1));
        await _manager.ProcessAsync(TodayUtc);

        item.MarkConsumed();
        await _manager.ProcessAsync(TodayUtc);

        var warning = _stored.ShouldHaveSingleItem();
        warning.IsActive.ShouldBeFalse();
        warning.DaysRemaining.ShouldBe(1);
    }

    [Fact]
    public async Task Un_item_sin_fecha_desactiva_el_aviso_y_conserva_la_fecha_que_lo_origino()
    {
        var item = AddItem(TodayUtc.AddDays(1));
        await _manager.ProcessAsync(TodayUtc);

        item.SetExpirationDate(null);
        await _manager.ProcessAsync(TodayUtc);

        var warning = _stored.ShouldHaveSingleItem();
        warning.IsActive.ShouldBeFalse();
        warning.ExpirationDate.ShouldBe(TodayUtc.AddDays(1));
    }

    [Fact]
    public async Task Un_item_sin_fecha_o_consumido_no_genera_aviso_nuevo()
    {
        AddItem(null);
        var consumed = AddItem(TodayUtc);
        consumed.MarkConsumed();

        await _manager.ProcessAsync(TodayUtc);

        _stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task Cada_item_se_procesa_en_su_propia_unidad_de_trabajo_transaccional()
    {
        AddItem(TodayUtc.AddDays(1));
        AddItem(TodayUtc.AddDays(10));

        await _manager.ProcessAsync(TodayUtc);

        _unitOfWorkManager.Received(1).Begin(Arg.Is<AbpUnitOfWorkOptions>(x => !x.IsTransactional), true);
        _unitOfWorkManager.Received(2).Begin(Arg.Is<AbpUnitOfWorkOptions>(x => x.IsTransactional), true);
        _stored.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Un_item_borrado_entre_la_lectura_y_el_proceso_se_omite()
    {
        var deleted = new PantryItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TodayUtc);
        _items.GetListAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<PantryItem> { deleted });

        await _manager.ProcessAsync(TodayUtc);

        _stored.ShouldBeEmpty();
        await _warnings.DidNotReceiveWithAnyArgs().InsertAsync(default!, default, default);
    }

    [Fact]
    public async Task Si_otra_ejecucion_inserto_primero_reintenta_y_actualiza_ese_aviso()
    {
        var item = AddItem(TodayUtc.AddDays(2));
        var competitor = new ExpirationWarning(Guid.NewGuid(), item.Id, TodayUtc.AddDays(2), 2);
        var calls = 0;
        _warnings.InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns<ExpirationWarning>(call =>
            {
                calls++;
                // La otra ejecución ganó la clave única: su aviso ya está guardado.
                _stored.Add(competitor);
                throw new InvalidOperationException("Clave duplicada.", new FakeDbException());
            });

        await _manager.ProcessAsync(TodayUtc);

        calls.ShouldBe(1);
        var warning = _stored.ShouldHaveSingleItem();
        warning.Id.ShouldBe(competitor.Id);
        warning.IsActive.ShouldBeTrue();
        await _warnings.Received(1).UpdateAsync(competitor, Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Un_segundo_error_de_base_de_datos_se_propaga()
    {
        AddItem(TodayUtc);
        _warnings.InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns<ExpirationWarning>(_ => throw new InvalidOperationException("Error.", new FakeDbException()));

        await Should.ThrowAsync<InvalidOperationException>(() => _manager.ProcessAsync(TodayUtc));

        await _warnings.Received(2).InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Un_error_que_no_es_de_base_de_datos_no_se_reintenta()
    {
        AddItem(TodayUtc);
        _warnings.InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns<ExpirationWarning>(_ => throw new InvalidOperationException("Otro error."));

        await Should.ThrowAsync<InvalidOperationException>(() => _manager.ProcessAsync(TodayUtc));

        await _warnings.Received(1).InsertAsync(Arg.Any<ExpirationWarning>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Una_cancelacion_detiene_el_proceso_antes_del_primer_item()
    {
        AddItem(TodayUtc);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Should.ThrowAsync<OperationCanceledException>(() => _manager.ProcessAsync(TodayUtc, cancellation.Token));

        _stored.ShouldBeEmpty();
    }

    private PantryItem AddItem(DateOnly? expirationDate)
    {
        var item = new PantryItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), expirationDate);
        _stock.Add(item);
        return item;
    }

    private ExpirationWarning Store(ExpirationWarning warning)
    {
        _stored.Add(warning);
        return warning;
    }

    private sealed class FakeDbException : DbException
    {
        public FakeDbException() : base("Violación de clave única simulada.")
        {
        }
    }
}
