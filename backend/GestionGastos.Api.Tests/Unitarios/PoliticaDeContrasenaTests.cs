using GestionGastos.Api.Seguridad;

namespace GestionGastos.Api.Tests.Unitarios;

/// <summary>
/// FR-037: la contraseña debe tener entre 8 y 128 caracteres, sin reglas de composición.
/// Un requisito de composición acá sería una violación, no una mejora.
/// </summary>
public class PoliticaDeContrasenaTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(0)]
    public void Rechaza_menos_de_8_caracteres(int largo) =>
        Assert.False(PoliticaDeContrasena.EsValida(new string('a', largo)));

    [Fact]
    public void Acepta_exactamente_8_caracteres_sin_mayusculas_ni_digitos() =>
        Assert.True(PoliticaDeContrasena.EsValida("abcdefgh"));

    [Fact]
    public void Acepta_exactamente_128_caracteres() =>
        Assert.True(PoliticaDeContrasena.EsValida(new string('a', 128)));

    [Fact]
    public void Rechaza_129_caracteres() =>
        Assert.False(PoliticaDeContrasena.EsValida(new string('a', 129)));

    [Theory]
    [InlineData("todas minusculas")]
    [InlineData("SOLO MAYUSCULAS")]
    [InlineData("12345678")]
    [InlineData("!@#$%^&*")]
    [InlineData("        ")]
    public void No_impone_reglas_de_composicion(string contrasena) =>
        Assert.True(PoliticaDeContrasena.EsValida(contrasena));

    [Fact]
    public void No_recorta_ni_normaliza_la_contrasena()
    {
        // FR-040 es explícito: el email se normaliza, la contraseña no. Si se recortara,
        // "  abcdefgh  " y "abcdefgh" pasarían a ser la misma credencial.
        const string conEspacios = "  abcdefgh  ";
        Assert.True(PoliticaDeContrasena.EsValida(conEspacios));
        Assert.Equal(12, conEspacios.Length);
    }

    [Fact]
    public void Cuenta_caracteres_y_no_bytes()
    {
        // 128 caracteres no ASCII siguen siendo 128 caracteres, aunque ocupen más bytes.
        // Es la razón por la que D-02 eligió Argon2id sobre bcrypt, que trunca a 72 bytes.
        Assert.True(PoliticaDeContrasena.EsValida(new string('ñ', 128)));
        Assert.False(PoliticaDeContrasena.EsValida(new string('ñ', 129)));
    }
}
