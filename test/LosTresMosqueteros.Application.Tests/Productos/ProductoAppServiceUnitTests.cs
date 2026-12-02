using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.ObjectMapping;
using Xunit;

namespace LosTresMosqueteros.Productos;

/// <summary>
/// Pruebas unitarias del catálogo interno administrado: alta, modificación y bloqueo de la baja.
/// La unicidad del código se verifica contra la base en ProductoUnicoTests (EntityFrameworkCore.Tests).
/// </summary>
public class ProductoAppServiceUnitTests : IDisposable
{
    private readonly IProductoRepository _repository = Substitute.For<IProductoRepository>();
    private readonly ServiceProvider _provider;
    private readonly ProductoAppService _service;

    public ProductoAppServiceUnitTests()
    {
        var mapper = Substitute.For<IObjectMapper>();
        mapper.Map<Producto, ProductoDto>(Arg.Any<Producto>()).Returns(call =>
        {
            var producto = call.Arg<Producto>();
            return new ProductoDto
            {
                Id = producto.Id,
                CodigoBarras = producto.CodigoBarras,
                Nombre = producto.Nombre,
                Ingredientes = producto.Ingredientes,
                Alergenos = producto.Alergenos
            };
        });

        _provider = new ServiceCollection()
            .AddSingleton(mapper)
            .AddSingleton<IGuidGenerator>(SimpleGuidGenerator.Instance)
            .BuildServiceProvider();
        _service = new ProductoAppService(_repository)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(_provider)
        };
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task El_alta_crea_un_producto_nuevo_y_no_acepta_devolver_uno_existente()
    {
        _repository.InsertarUnicoAsync(Arg.Any<Producto>(), false).Returns(call => call.Arg<Producto>());

        var result = await _service.CreateAsync(new CreateProductoDto
        {
            CodigoBarras = " 7791234567890 ",
            Nombre = " Galletitas ",
            Ingredientes = "Harina de trigo, maní",
            Alergenos = null
        });

        result.Id.ShouldNotBe(Guid.Empty);
        result.CodigoBarras.ShouldBe("7791234567890");
        result.Nombre.ShouldBe("Galletitas");
        result.Ingredientes.ShouldBe("Harina de trigo, maní");
        result.Alergenos.ShouldBeNull();
        await _repository.Received(1).InsertarUnicoAsync(
            Arg.Is<Producto>(x => x.Id == result.Id && x.CodigoBarras == "7791234567890"), false);
        await _repository.DidNotReceive().InsertarUnicoAsync(Arg.Any<Producto>(), true);
    }

    [Fact]
    public async Task La_modificacion_delega_la_unicidad_en_el_repositorio_y_devuelve_el_producto_guardado()
    {
        var id = Guid.NewGuid();
        var guardado = new Producto(id, "7791234567890", "Galletitas sin maní", "Harina de trigo", "en:gluten");
        _repository.ActualizarUnicoAsync(id, "7791234567890", "Galletitas sin maní", "Harina de trigo", "en:gluten")
            .Returns(guardado);

        var result = await _service.UpdateAsync(id, new CreateProductoDto
        {
            CodigoBarras = "7791234567890",
            Nombre = "Galletitas sin maní",
            Ingredientes = "Harina de trigo",
            Alergenos = "en:gluten"
        });

        result.Id.ShouldBe(id);
        result.Nombre.ShouldBe("Galletitas sin maní");
        result.Ingredientes.ShouldBe("Harina de trigo");
        result.Alergenos.ShouldBe("en:gluten");
        await _repository.Received(1).ActualizarUnicoAsync(
            id, "7791234567890", "Galletitas sin maní", "Harina de trigo", "en:gluten");
    }

    [Fact]
    public async Task La_baja_se_rechaza_sin_tocar_el_repositorio()
    {
        var id = Guid.NewGuid();

        await Should.ThrowAsync<UserFriendlyException>(() => _service.DeleteAsync(id));

        await _repository.DidNotReceiveWithAnyArgs().DeleteAsync(default(Guid));
        await _repository.DidNotReceiveWithAnyArgs().DeleteAsync(default(Producto)!);
    }
}
