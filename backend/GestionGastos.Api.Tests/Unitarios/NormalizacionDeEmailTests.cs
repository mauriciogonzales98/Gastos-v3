using GestionGastos.Api.Comun;

namespace GestionGastos.Api.Tests.Unitarios;

/// <summary>
/// FR-040: el email se normaliza a minúsculas y sin espacios al borde antes de registrarlo
/// o compararlo, de modo que la unicidad del alta y el login sean insensibles a mayúsculas.
/// </summary>
public class NormalizacionDeEmailTests
{
    [Theory]
    [InlineData("ana@ejemplo.com", "ana@ejemplo.com")]
    [InlineData("ANA@EJEMPLO.COM", "ana@ejemplo.com")]
    [InlineData("Ana@Ejemplo.Com", "ana@ejemplo.com")]
    [InlineData("  ana@ejemplo.com  ", "ana@ejemplo.com")]
    [InlineData("\tANA@ejemplo.com \n", "ana@ejemplo.com")]
    public void Normalizar_pasa_a_minusculas_y_recorta(string entrada, string esperado) =>
        Assert.Equal(esperado, NormalizacionDeEmail.Normalizar(entrada));

    [Fact]
    public void Dos_escrituras_del_mismo_email_colisionan_tras_normalizar()
    {
        // Es lo que hace que el índice único rechace el alta duplicada de AC-02.
        Assert.Equal(
            NormalizacionDeEmail.Normalizar("ANA@ejemplo.com "),
            NormalizacionDeEmail.Normalizar("  ana@EJEMPLO.com"));
    }

    [Theory]
    [InlineData("ana@ejemplo.com")]
    [InlineData("ana.perez+etiqueta@sub.ejemplo.com.ar")]
    public void Acepta_direcciones_validas(string email) =>
        Assert.True(NormalizacionDeEmail.EsValido(NormalizacionDeEmail.Normalizar(email)));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sin-arroba")]
    [InlineData("@sin-usuario.com")]
    [InlineData("sin-dominio@")]
    [InlineData("dos@@arrobas.com")]
    [InlineData("con espacio@ejemplo.com")]
    public void Rechaza_direcciones_invalidas(string email) =>
        Assert.False(NormalizacionDeEmail.EsValido(NormalizacionDeEmail.Normalizar(email)));

    [Fact]
    public void Rechaza_email_de_mas_de_254_caracteres()
    {
        // FR-001 fija el máximo en 254.
        var largo = new string('a', 244) + "@ejemplo.com"; // 256
        Assert.True(largo.Length > 254);
        Assert.False(NormalizacionDeEmail.EsValido(largo));

        var justo = new string('a', 242) + "@ejemplo.com"; // 254
        Assert.Equal(254, justo.Length);
        Assert.True(NormalizacionDeEmail.EsValido(justo));
    }
}
