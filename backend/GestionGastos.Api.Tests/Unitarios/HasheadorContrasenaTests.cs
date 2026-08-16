using GestionGastos.Api.Seguridad;

namespace GestionGastos.Api.Tests.Unitarios;

/// <summary>
/// FR-035 y SC-006: la contraseña nunca se almacena de forma recuperable.
/// </summary>
public class HasheadorContrasenaTests
{
    private readonly HasheadorContrasena _hasheador = new();

    [Fact]
    public void El_hash_no_contiene_la_contrasena_en_claro()
    {
        const string contrasena = "unaContrasenaSecreta";
        var registro = _hasheador.Hashear(contrasena);

        Assert.DoesNotContain(contrasena, registro, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("$argon2id$", registro);
    }

    [Fact]
    public void Verificar_acepta_la_contrasena_correcta() =>
        Assert.True(_hasheador.Verificar("abcdefgh", _hasheador.Hashear("abcdefgh")));

    [Theory]
    [InlineData("abcdefgi")]
    [InlineData("abcdefg")]
    [InlineData("ABCDEFGH")]
    [InlineData("")]
    public void Verificar_rechaza_cualquier_otra_contrasena(string otra) =>
        Assert.False(_hasheador.Verificar(otra, _hasheador.Hashear("abcdefgh")));

    [Fact]
    public void Dos_hashes_de_la_misma_contrasena_son_distintos()
    {
        // Salt aleatorio por usuario: sin esto, dos cuentas con la misma contraseña
        // tendrían el mismo hash y una tabla precalculada las rompería juntas.
        Assert.NotEqual(_hasheador.Hashear("abcdefgh"), _hasheador.Hashear("abcdefgh"));
    }

    [Fact]
    public void Distingue_contrasenas_que_comparten_los_primeros_72_bytes()
    {
        // Este es exactamente el caso que descartó bcrypt en D-02: bcrypt trunca a 72 bytes
        // y trataría estas dos como la misma credencial.
        var basePrefijo = new string('a', 72);
        var registro = _hasheador.Hashear(basePrefijo + "UNO");

        Assert.True(_hasheador.Verificar(basePrefijo + "UNO", registro));
        Assert.False(_hasheador.Verificar(basePrefijo + "DOS", registro));
    }

    [Fact]
    public void Soporta_el_maximo_de_128_caracteres_no_ascii()
    {
        var contrasena = new string('ñ', 128);
        Assert.True(_hasheador.Verificar(contrasena, _hasheador.Hashear(contrasena)));
    }

    [Theory]
    [InlineData("no-es-un-registro")]
    [InlineData("$argon2id$v=19$roto")]
    [InlineData("$argon2id$v=19$m=19456,t=2,p=1$no-es-base64!$tampoco!")]
    [InlineData("")]
    public void Verificar_rechaza_un_registro_malformado_sin_lanzar(string registro) =>
        Assert.False(_hasheador.Verificar("abcdefgh", registro));

    [Fact]
    public void El_registro_conserva_sus_parametros_para_poder_subirlos_despues()
    {
        var registro = _hasheador.Hashear("abcdefgh");
        Assert.Contains("m=19456,t=2,p=1", registro);
    }
}
