using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Xunit;

namespace LosTresMosqueteros.Preferences;

/// <summary>
/// Pruebas unitarias de RF-11: consulta inicial, alta y actualización de las preferencias
/// del usuario de la sesión, con el repositorio simulado.
/// </summary>
public class PreferenceAppServiceTests : IDisposable
{
    private readonly PreferenceTestContext _context = new();
    private readonly PreferenceAppService _service;

    public PreferenceAppServiceTests()
    {
        _service = new PreferenceAppService(_context.Repository)
        {
            LazyServiceProvider = _context.LazyServiceProvider
        };
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task La_primera_consulta_devuelve_los_valores_iniciales_sin_guardar_una_fila()
    {
        var result = await _service.GetAsync();

        result.ShowAlerts.ShouldBeTrue();
        result.WatchedItems.ShouldBeEmpty();
        result.PhotoDataUrl.ShouldBeNull();
        _context.Stored.ShouldBeEmpty();
        await _context.Repository.DidNotReceiveWithAnyArgs().InsertAsync(default!, default, default);
        await _context.Repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default, default);
    }

    [Fact]
    public async Task La_primera_actualizacion_crea_la_preferencia_del_usuario_de_la_sesion()
    {
        var result = await _service.UpdateAsync(new UpdateUserPreferenceDto
        {
            ShowAlerts = false,
            WatchedItems = new List<string?> { "maní", "  leche  " }
        });

        result.ShowAlerts.ShouldBeFalse();
        result.WatchedItems.ShouldBe(new[] { "leche", "maní" });
        var stored = _context.Stored.ShouldHaveSingleItem();
        stored.UserId.ShouldBe(_context.SessionUserId);
        await _context.Repository.Received(1).InsertAsync(
            Arg.Is<UserPreference>(x => x.UserId == _context.SessionUserId), true, Arg.Any<CancellationToken>());
        await _context.Repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default, default);
    }

    [Fact]
    public async Task Una_segunda_actualizacion_modifica_la_misma_fila()
    {
        await _service.UpdateAsync(new UpdateUserPreferenceDto { ShowAlerts = true, WatchedItems = new() { "maní" } });
        var first = _context.Stored.ShouldHaveSingleItem();

        var result = await _service.UpdateAsync(new UpdateUserPreferenceDto
        {
            ShowAlerts = false,
            WatchedItems = new() { "gluten" }
        });

        result.ShowAlerts.ShouldBeFalse();
        result.WatchedItems.ShouldBe(new[] { "gluten" });
        _context.Stored.ShouldHaveSingleItem().Id.ShouldBe(first.Id);
        await _context.Repository.Received(1).InsertAsync(Arg.Any<UserPreference>(), true, Arg.Any<CancellationToken>());
        await _context.Repository.Received(1).UpdateAsync(first, true, Arg.Any<CancellationToken>());

        var reread = await _service.GetAsync();
        reread.ShowAlerts.ShouldBeFalse();
        reread.WatchedItems.ShouldBe(new[] { "gluten" });
    }

    [Fact]
    public async Task Cambiar_mostrar_alertas_afecta_solo_al_usuario_de_la_sesion()
    {
        var ana = Guid.NewGuid();
        var beto = Guid.NewGuid();
        var otherUser = _context.Seed(beto, showAlerts: true, "leche");

        _context.SessionUserId = ana;
        await _service.UpdateAsync(new UpdateUserPreferenceDto { ShowAlerts = true, WatchedItems = new() { "maní" } });
        await _service.UpdateAsync(new UpdateUserPreferenceDto { ShowAlerts = false, WatchedItems = new() { "maní" } });

        (await _service.GetAsync()).ShowAlerts.ShouldBeFalse();

        _context.SessionUserId = beto;
        var betoResult = await _service.GetAsync();
        betoResult.ShowAlerts.ShouldBeTrue();
        betoResult.WatchedItems.ShouldBe(new[] { "leche" });
        otherUser.ShowAlerts.ShouldBeTrue();
        await _context.Repository.DidNotReceive().UpdateAsync(otherUser, Arg.Any<bool>(), Arg.Any<CancellationToken>());

        // Un tercer usuario sin fila sigue recibiendo el valor inicial.
        _context.SessionUserId = Guid.NewGuid();
        (await _service.GetAsync()).ShowAlerts.ShouldBeTrue();
        _context.Stored.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Una_actualizacion_invalida_no_crea_la_fila()
    {
        await Should.ThrowAsync<ArgumentException>(() => _service.UpdateAsync(new UpdateUserPreferenceDto
        {
            ShowAlerts = false,
            WatchedItems = new() { "   " }
        }));

        _context.Stored.ShouldBeEmpty();
        await _context.Repository.DidNotReceiveWithAnyArgs().InsertAsync(default!, default, default);
        (await _service.GetAsync()).ShowAlerts.ShouldBeTrue();
    }
}
