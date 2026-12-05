using System;
using Shouldly;
using Xunit;

namespace LosTresMosqueteros.Productos;

/// <summary>
/// Datos que usa la comparación con preferencias (RF-12): la modificación administrativa
/// puede reemplazarlos o dejarlos sin informar, y en ese caso quedan como no disponibles.
/// </summary>
public class ProductoDatosAlimentariosTests
{
    [Fact]
    public void La_modificacion_reemplaza_ingredientes_y_alergenos()
    {
        var producto = new Producto(Guid.NewGuid(), "7791234567890", "Galletitas", "Harina", "en:gluten");

        producto.SetIngredientes("Harina de trigo, maní");
        producto.SetAlergenos("en:gluten, en:peanuts");

        producto.Ingredientes.ShouldBe("Harina de trigo, maní");
        producto.Alergenos.ShouldBe("en:gluten, en:peanuts");
        producto.Nombre.ShouldBe("Galletitas");
    }

    [Fact]
    public void La_modificacion_puede_dejar_los_datos_sin_informar()
    {
        var producto = new Producto(Guid.NewGuid(), "7791234567890", "Galletitas", "Harina", "en:gluten");

        producto.SetIngredientes(null);
        producto.SetAlergenos(null);

        producto.Ingredientes.ShouldBeNull();
        producto.Alergenos.ShouldBeNull();
    }
}
