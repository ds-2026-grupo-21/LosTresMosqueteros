using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using LosTresMosqueteros.Preferences;
using LosTresMosqueteros.Productos;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp.Application.Dtos;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace LosTresMosqueteros.Pantry;

public class PantryAppServiceTests : IDisposable
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Producto _product = new(Guid.NewGuid(), "12345678", "Arroz");
    private readonly List<PantryItem> _stock = new();
    private readonly IRepository<PantryItem, Guid> _items = Substitute.For<IRepository<PantryItem, Guid>>();
    private readonly IRepository<ExpirationWarning, Guid> _warnings = Substitute.For<IRepository<ExpirationWarning, Guid>>();
    private readonly ServiceProvider _provider;
    private readonly PantryAppService _service;

    public PantryAppServiceTests()
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(_owner);
        var clock = Substitute.For<IClock>();
        clock.Now.Returns(new DateTime(2026, 11, 24, 0, 5, 0, DateTimeKind.Utc));
        _provider = new ServiceCollection()
            .AddSingleton(user)
            .AddSingleton(clock)
            .AddSingleton<IGuidGenerator>(SimpleGuidGenerator.Instance)
            .AddSingleton<IAsyncQueryableExecuter, AsyncQueryableExecuter>()
            .BuildServiceProvider();

        var products = Substitute.For<IRepository<Producto, Guid>>();
        products.FindAsync(_product.Id).Returns(_product);
        _items.GetQueryableAsync().Returns(_stock.AsQueryable());
        _items.FindAsync(Arg.Any<Expression<Func<PantryItem, bool>>>())
            .Returns(call => _stock.AsQueryable().SingleOrDefault(call.Arg<Expression<Func<PantryItem, bool>>>()));
        _service = new PantryAppService(_items, products, _warnings, new FoodWarningEvaluatorFake())
        {
            LazyServiceProvider = new AbpLazyServiceProvider(_provider)
        };
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task La_paginacion_y_el_total_se_calculan_sobre_los_items_propios()
    {
        var first = new PantryItem(Guid.NewGuid(), _owner, _product.Id) { CreationTime = new DateTime(2026, 11, 23) };
        var second = new PantryItem(Guid.NewGuid(), _owner, _product.Id) { CreationTime = new DateTime(2026, 11, 22) };
        var other = new PantryItem(Guid.NewGuid(), Guid.NewGuid(), _product.Id) { CreationTime = new DateTime(2026, 11, 24) };
        _stock.AddRange(new[] { second, other, first });

        var page = await _service.GetListAsync(new PagedResultRequestDto { SkipCount = 1, MaxResultCount = 1 });
        page.TotalCount.ShouldBe(2);
        page.Items.ShouldHaveSingleItem().Id.ShouldBe(second.Id);
        var end = await _service.GetListAsync(new PagedResultRequestDto { SkipCount = 2, MaxResultCount = 1 });
        end.TotalCount.ShouldBe(2);
        end.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task El_alta_usa_el_usuario_de_la_sesion_y_devuelve_los_datos_del_item()
    {
        var created = await _service.CreateAsync(new CreatePantryItemDto
        {
            ProductId = _product.Id, Quantity = 1.5m, Unit = " kg ",
            ExpirationDate = new DateOnly(2026, 11, 27), PrivateNote = "Estante alto"
        });

        await _items.Received(1).InsertAsync(Arg.Is<PantryItem>(x => x.Id == created.Id && x.OwnerId == _owner));
        created.ProductName.ShouldBe("Arroz");
        created.Quantity.ShouldBe(1.5m);
        created.Unit.ShouldBe("kg");
        created.PrivateNote.ShouldBe("Estante alto");
        created.DaysRemaining.ShouldBe(3);
        created.Advertencias.ShouldNotBeNull();
    }

    [Fact]
    public async Task Un_producto_inexistente_no_genera_un_item()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            _service.CreateAsync(new CreatePantryItemDto { ProductId = Guid.NewGuid() }));
        await _items.DidNotReceiveWithAnyArgs().InsertAsync(default!);
    }

    [Fact]
    public async Task Editar_detalles_conserva_la_nota_hasta_borrarla_expresamente()
    {
        var item = new PantryItem(Guid.NewGuid(), _owner, _product.Id);
        item.UpdatePrivateNote("Estante alto");
        _stock.Add(item);

        var edited = await _service.UpdateAsync(item.Id, new UpdatePantryItemDto { Quantity = 3m, Unit = " bolsas " });
        edited.Quantity.ShouldBe(3m);
        edited.Unit.ShouldBe("bolsas");
        edited.PrivateNote.ShouldBe("Estante alto");
        var cleared = await _service.UpdateAsync(item.Id, new UpdatePantryItemDto { PrivateNote = null });
        cleared.PrivateNote.ShouldBeNull();

        await _service.MarkConsumedAsync(item.Id);
        (await _service.GetAsync(item.Id)).Status.ShouldBe(PantryItemStatus.Consumed);
        await _items.Received(3).UpdateAsync(item);
    }

    [Fact]
    public async Task Leer_editar_consumir_y_eliminar_un_item_ajeno_se_rechazan_sin_escrituras()
    {
        var item = new PantryItem(Guid.NewGuid(), Guid.NewGuid(), _product.Id);
        item.UpdatePrivateNote("Otra despensa");
        _stock.Add(item);

        await Should.ThrowAsync<EntityNotFoundException>(() => _service.GetAsync(item.Id));
        await Should.ThrowAsync<EntityNotFoundException>(() => _service.UpdateAsync(item.Id, new UpdatePantryItemDto { PrivateNote = null }));
        await Should.ThrowAsync<EntityNotFoundException>(() => _service.MarkConsumedAsync(item.Id));
        await Should.ThrowAsync<EntityNotFoundException>(() => _service.DeleteAsync(item.Id));

        item.PrivateNote.ShouldBe("Otra despensa");
        item.Status.ShouldBe(PantryItemStatus.Active);
        await _items.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
        await _items.DidNotReceive().DeleteAsync(Arg.Any<PantryItem>());
        await _warnings.DidNotReceive().DeleteAsync(Arg.Any<ExpirationWarning>());
    }

    [Fact]
    public async Task Eliminar_un_item_solo_quita_sus_avisos()
    {
        var item = new PantryItem(Guid.NewGuid(), _owner, _product.Id);
        _stock.Add(item);
        var date = new DateOnly(2026, 11, 25);
        var ownWarning = new ExpirationWarning(Guid.NewGuid(), item.Id, date, 1);
        var otherWarning = new ExpirationWarning(Guid.NewGuid(), Guid.NewGuid(), date, 1);
        var warnings = new[] { ownWarning, otherWarning }.AsQueryable();
        _warnings.GetListAsync(Arg.Any<Expression<Func<ExpirationWarning, bool>>>())
            .Returns(call => warnings.Where(call.Arg<Expression<Func<ExpirationWarning, bool>>>()).ToList());

        await _service.DeleteAsync(item.Id);

        await _warnings.Received(1).DeleteAsync(ownWarning);
        await _warnings.DidNotReceive().DeleteAsync(otherWarning);
        await _items.Received(1).DeleteAsync(item);
    }
}
