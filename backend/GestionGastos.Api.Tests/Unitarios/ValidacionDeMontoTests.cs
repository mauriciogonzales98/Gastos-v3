using GestionGastos.Api.Comun;
using GestionGastos.Api.Dominio;

namespace GestionGastos.Api.Tests.Unitarios;

/// <summary>
/// FR-017 y AC-18. Es el test de dos monedas del Principio V en la capa de validación: la
/// misma cifra puede ser válida en una moneda e inválida en otra, y eso tiene que salir del
/// dato de la moneda, no de una constante.
/// </summary>
public class ValidacionDeMontoTests
{
    private static readonly Moneda Peso = new()
    {
        Codigo = "ARS", NombreParaMostrar = "Peso argentino", Decimales = 2, EsPredeterminada = true,
    };

    private static readonly Moneda Yen = new()
    {
        Codigo = "JPY", NombreParaMostrar = "Yen japonés", Decimales = 0,
    };

    private static bool Valida(decimal monto, Moneda moneda) =>
        ValidacionDeMonto.EsValido(monto, moneda, out _);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.01)]
    public void Rechaza_cero_y_negativos(decimal monto) =>
        Assert.False(Valida(monto, Peso));

    [Theory]
    [InlineData(1)]
    [InlineData(0.01)]
    [InlineData(1234.56)]
    public void Acepta_montos_validos_en_una_moneda_de_dos_decimales(decimal monto) =>
        Assert.True(Valida(monto, Peso));

    [Fact]
    public void Rechaza_mas_decimales_de_los_que_admite_la_moneda() =>
        Assert.False(Valida(10.999m, Peso));

    // --- Dos monedas: la misma cifra, distinto veredicto (Principio V) ---

    [Fact]
    public void Una_moneda_sin_centavos_rechaza_lo_que_el_peso_acepta()
    {
        Assert.True(Valida(1234.56m, Peso));
        Assert.False(Valida(1234.56m, Yen));
    }

    [Fact]
    public void Una_moneda_sin_centavos_acepta_enteros() =>
        Assert.True(Valida(1234m, Yen));

    [Fact]
    public void El_motivo_nombra_la_moneda_que_lo_causo()
    {
        ValidacionDeMonto.EsValido(1234.56m, Yen, out var motivo);
        Assert.Contains("Yen japonés", motivo);
    }

    // --- Límite de 13 dígitos enteros (FR-017) ---

    [Fact]
    public void Acepta_13_digitos_enteros() =>
        Assert.True(Valida(9_999_999_999_999.99m, Peso));

    [Fact]
    public void Rechaza_14_digitos_enteros() =>
        Assert.False(Valida(10_000_000_000_000.00m, Peso));

    [Fact]
    public void El_limite_de_enteros_es_igual_para_toda_moneda()
    {
        // FR-017: los 13 dígitos enteros aplican por igual; lo que depende de la moneda son
        // los decimales (money CHK001).
        Assert.True(Valida(9_999_999_999_999m, Yen));
        Assert.False(Valida(10_000_000_000_000m, Yen));
    }

    [Fact]
    public void Un_cero_final_no_cuenta_como_decimal_de_mas()
    {
        // 10.50m declara escala 2, pero su valor tiene un solo decimal significativo.
        var unDecimal = new Moneda { Codigo = "XXX", NombreParaMostrar = "Prueba", Decimales = 1 };
        Assert.True(Valida(10.50m, unDecimal));
    }
}
