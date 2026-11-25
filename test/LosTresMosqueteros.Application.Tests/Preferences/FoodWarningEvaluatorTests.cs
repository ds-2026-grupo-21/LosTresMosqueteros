using System;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace LosTresMosqueteros.Preferences;

/// <summary>
/// Pruebas unitarias del evaluador real: lee las preferencias del usuario de la sesión
/// (repositorio simulado) y aplica la regla de dominio de comparación.
/// </summary>
public class FoodWarningEvaluatorTests : IDisposable
{
    private const string IngredientesConMani = "Harina de trigo, maní tostado, azúcar";

    private readonly PreferenceTestContext _context = new();
    private readonly FoodWarningEvaluator _evaluator;

    public FoodWarningEvaluatorTests()
    {
        _evaluator = _context.CreateEvaluator();
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Informa_la_coincidencia_en_ingredientes_y_los_alergenos_faltantes_en_el_mismo_producto()
    {
        _context.Seed(_context.SessionUserId, showAlerts: true, "Maní");

        var result = await _evaluator.EvaluateAsync(IngredientesConMani, null);

        result.HasPreferences.ShouldBeTrue();
        result.ShowAlerts.ShouldBeTrue();
        var match = result.Matches.ShouldHaveSingleItem();
        match.Preference.ShouldBe("Maní");
        match.Field.ShouldBe(FoodField.Ingredients);
        // El dato ausente queda "no verificable"; no se informa como "sin riesgo".
        result.Unverifiable.ShouldBe(new[] { FoodField.Allergens });
    }

    [Fact]
    public async Task Un_usuario_sin_preferencias_no_recibe_coincidencias_con_el_mismo_producto()
    {
        _context.Seed(Guid.NewGuid(), showAlerts: true, "Maní");

        var result = await _evaluator.EvaluateAsync(IngredientesConMani, null);

        result.HasPreferences.ShouldBeFalse();
        result.Matches.ShouldBeEmpty();
        result.ShowAlerts.ShouldBeTrue();
        result.Unverifiable.ShouldBe(new[] { FoodField.Allergens });
    }

    [Fact]
    public async Task Una_preferencia_guardada_sin_entradas_no_tiene_preferencias_pero_conserva_mostrar_alertas()
    {
        _context.Seed(_context.SessionUserId, showAlerts: false);

        var result = await _evaluator.EvaluateAsync(IngredientesConMani, "en:peanuts");

        result.HasPreferences.ShouldBeFalse();
        result.Matches.ShouldBeEmpty();
        result.ShowAlerts.ShouldBeFalse();
        result.Unverifiable.ShouldBeEmpty();
    }

    [Fact]
    public async Task Con_mostrar_alertas_desactivado_igual_devuelve_el_resultado_y_el_valor_guardado()
    {
        _context.Seed(_context.SessionUserId, showAlerts: false, "maní");

        var result = await _evaluator.EvaluateAsync(IngredientesConMani, null);

        result.ShowAlerts.ShouldBeFalse();
        result.HasPreferences.ShouldBeTrue();
        result.Matches.ShouldHaveSingleItem().Field.ShouldBe(FoodField.Ingredients);
        result.Unverifiable.ShouldBe(new[] { FoodField.Allergens });
    }

    [Fact]
    public async Task Usa_solo_las_preferencias_del_usuario_de_la_sesion()
    {
        var other = Guid.NewGuid();
        _context.Seed(other, showAlerts: false, "maní");
        _context.Seed(_context.SessionUserId, showAlerts: true, "leche");

        var result = await _evaluator.EvaluateAsync(IngredientesConMani, "en:peanuts");

        result.HasPreferences.ShouldBeTrue();
        result.ShowAlerts.ShouldBeTrue();
        result.Matches.ShouldBeEmpty();
        result.Unverifiable.ShouldBeEmpty();
    }

    [Fact]
    public async Task Informa_la_coincidencia_en_alergenos_cuando_ambos_campos_estan_completos()
    {
        _context.Seed(_context.SessionUserId, showAlerts: true, "peanuts");

        var result = await _evaluator.EvaluateAsync(IngredientesConMani, "en:peanuts");

        var match = result.Matches.ShouldHaveSingleItem();
        match.Preference.ShouldBe("peanuts");
        match.Field.ShouldBe(FoodField.Allergens);
        result.Unverifiable.ShouldBeEmpty();
    }
}
