using GestionGastos.Api.Dominio;
using GestionGastos.Api.Seguridad;

namespace GestionGastos.Api.Tests.Unitarios;

/// <summary>FR-047 y AC-54: bloqueo de 15 minutos tras 5 fallos consecutivos.</summary>
public class ControlDeIntentosTests
{
    private static readonly DateTime Ahora = new(2026, 8, 16, 12, 0, 0, DateTimeKind.Utc);

    private static Usuario NuevoUsuario() => new()
    {
        Email = "ana@ejemplo.com",
        HashContrasena = "irrelevante",
    };

    [Fact]
    public void Cuatro_fallos_no_bloquean()
    {
        var usuario = NuevoUsuario();
        for (var i = 0; i < 4; i++)
        {
            ControlDeIntentos.RegistrarFallo(usuario, Ahora);
        }

        Assert.False(ControlDeIntentos.EstaBloqueado(usuario, Ahora));
        Assert.Equal(4, usuario.IntentosFallidos);
    }

    [Fact]
    public void El_quinto_fallo_bloquea_por_15_minutos()
    {
        var usuario = NuevoUsuario();
        for (var i = 0; i < 5; i++)
        {
            ControlDeIntentos.RegistrarFallo(usuario, Ahora);
        }

        Assert.True(ControlDeIntentos.EstaBloqueado(usuario, Ahora));
        Assert.True(ControlDeIntentos.EstaBloqueado(usuario, Ahora.AddMinutes(14)));
        Assert.False(ControlDeIntentos.EstaBloqueado(usuario, Ahora.AddMinutes(15).AddSeconds(1)));
    }

    [Fact]
    public void Un_exito_limpia_contador_y_bloqueo()
    {
        var usuario = NuevoUsuario();
        for (var i = 0; i < 5; i++)
        {
            ControlDeIntentos.RegistrarFallo(usuario, Ahora);
        }

        ControlDeIntentos.RegistrarExito(usuario);

        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Null(usuario.BloqueadoHasta);
        Assert.False(ControlDeIntentos.EstaBloqueado(usuario, Ahora));
    }

    [Fact]
    public void Un_usuario_nuevo_no_esta_bloqueado() =>
        Assert.False(ControlDeIntentos.EstaBloqueado(NuevoUsuario(), Ahora));

    [Fact]
    public void Tras_vencer_el_bloqueo_un_fallo_mas_vuelve_a_bloquear()
    {
        // El contador no se resetea al bloquear: si la persona vuelve tras los 15 minutos y
        // sigue equivocándose, se la vuelve a bloquear sin regalarle otros 5 intentos.
        var usuario = NuevoUsuario();
        for (var i = 0; i < 5; i++)
        {
            ControlDeIntentos.RegistrarFallo(usuario, Ahora);
        }

        var despues = Ahora.AddMinutes(16);
        Assert.False(ControlDeIntentos.EstaBloqueado(usuario, despues));

        ControlDeIntentos.RegistrarFallo(usuario, despues);
        Assert.True(ControlDeIntentos.EstaBloqueado(usuario, despues));
    }
}
