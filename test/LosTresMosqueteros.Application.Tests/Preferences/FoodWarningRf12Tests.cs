using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LosTresMosqueteros.Pantry;
using LosTresMosqueteros.Productos;
using NSubstitute;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.ObjectMapping;
using Xunit;

namespace LosTresMosqueteros.Preferences;

/// <summary>
/// RF-12 de punta a punta en la capa de aplicación: consultar, guardar y agregar a la despensa
/// usan el evaluador real (no el falso) y un proveedor externo simulado.
/// El mismo producto tiene una coincidencia en ingredientes y no trae alérgenos.
/// </summary>
public class FoodWarningRf12Tests : IDisposable
{
    private const string Codigo = "7790000000017";
    private const string Ingredientes = "Harina de trigo, maní tostado, azúcar";

    private readonly PreferenceTestContext _context = new();
    private readonly IExternalProductCatalogClient _catalog = Substitute.For<IExternalProductCatalogClient>();

    public FoodWarningRf12Tests()
    {
        _catalog.GetByBarcodeAsync(Codigo).Returns(_ => new ExternalProductDto
        {
            Resultado = ResultadoConsultaExterna.Encontrado,
            CodigoBarras = Codigo,
            Nombre = "Galletitas",
            Ingredientes = Ingredientes,
            Alergenos = new List<string>()
        });
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Al_consultar_se_informan_la_coincidencia_y_los_alergenos_no_verificables()
    {
        _context.Seed(_context.SessionUserId, showAlerts: true, "maní");
        var service = new ConsultaProductoExternoAppService(
            _catalog, Substitute.For<IExternalProductSearchClient>(), _context.CreateEvaluator());

        var result = await service.GetAsync(new ConsultarProductoExternoDto { CodigoBarras = Codigo });

        ShouldWarnAboutMani(result.Advertencias, showAlerts: true);
    }

    [Fact]
    public async Task Al_consultar_un_usuario_sin_preferencias_no_recibe_coincidencias()
    {
        _context.Seed(Guid.NewGuid(), showAlerts: true, "maní");
        var service = new ConsultaProductoExternoAppService(
            _catalog, Substitute.For<IExternalProductSearchClient>(), _context.CreateEvaluator());

        var result = await service.GetAsync(new ConsultarProductoExternoDto { CodigoBarras = Codigo });

        result.Advertencias.ShouldNotBeNull();
        result.Advertencias.HasPreferences.ShouldBeFalse();
        result.Advertencias.Matches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Al_guardar_se_informa_el_mismo_resultado_con_los_datos_guardados()
    {
        _context.Seed(_context.SessionUserId, showAlerts: false, "maní");
        var repository = Substitute.For<IProductoRepository>();
        repository.InsertarUnicoAsync(Arg.Any<Producto>(), true).Returns(call => call.Arg<Producto>());
        var mapper = Substitute.For<IObjectMapper>();
        mapper.Map<Producto, ProductoDto>(Arg.Any<Producto>())
            .Returns(call => new ProductoDto { Id = call.Arg<Producto>().Id });
        var service = new GuardarProductoExternoAppService(
            repository, _catalog, SimpleGuidGenerator.Instance, mapper, _context.CreateEvaluator());

        var result = await service.SaveAsync(new ConsultarProductoExternoDto { CodigoBarras = Codigo });

        result.Resultado.ShouldBe(ResultadoConsultaExterna.Encontrado);
        ShouldWarnAboutMani(result.Advertencias, showAlerts: false);
        await repository.Received(1).InsertarUnicoAsync(
            Arg.Is<Producto>(x => x.Ingredientes == Ingredientes && x.Alergenos == null), true);
    }

    [Fact]
    public async Task Al_agregar_a_la_despensa_se_informa_el_resultado_sin_consultar_al_proveedor()
    {
        _context.Seed(_context.SessionUserId, showAlerts: true, "maní");
        var product = new Producto(Guid.NewGuid(), Codigo, "Galletitas", Ingredientes, null);
        var products = Substitute.For<IRepository<Producto, Guid>>();
        products.FindAsync(product.Id).Returns(product);
        var service = new PantryAppService(
            Substitute.For<IRepository<PantryItem, Guid>>(),
            products,
            Substitute.For<IRepository<ExpirationWarning, Guid>>(),
            _context.CreateEvaluator())
        {
            LazyServiceProvider = _context.LazyServiceProvider
        };

        var created = await service.CreateAsync(new CreatePantryItemDto { ProductId = product.Id });

        ShouldWarnAboutMani(created.Advertencias, showAlerts: true);
        await _catalog.DidNotReceiveWithAnyArgs().GetByBarcodeAsync(default!);

        // Con la sesión de otro usuario sin preferencias, el mismo producto no tiene coincidencias.
        _context.SessionUserId = Guid.NewGuid();
        var other = await service.CreateAsync(new CreatePantryItemDto { ProductId = product.Id });
        other.Advertencias.ShouldNotBeNull();
        other.Advertencias.HasPreferences.ShouldBeFalse();
        other.Advertencias.Matches.ShouldBeEmpty();
    }

    private static void ShouldWarnAboutMani(FoodWarningDto? warnings, bool showAlerts)
    {
        warnings.ShouldNotBeNull();
        warnings.HasPreferences.ShouldBeTrue();
        warnings.ShowAlerts.ShouldBe(showAlerts);
        var match = warnings.Matches.ShouldHaveSingleItem();
        match.Preference.ShouldBe("maní");
        match.Field.ShouldBe(FoodField.Ingredients);
        warnings.Unverifiable.ShouldBe(new[] { FoodField.Allergens });
    }
}
