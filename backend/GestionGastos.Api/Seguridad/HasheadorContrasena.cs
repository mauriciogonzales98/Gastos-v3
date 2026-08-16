using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace GestionGastos.Api.Seguridad;

/// <summary>
/// Hash de contraseñas con Argon2id (FR-035, D-02).
///
/// Argon2 y no bcrypt porque FR-037 admite contraseñas de hasta 128 caracteres y bcrypt
/// trunca la entrada a 72 bytes: dos contraseñas que compartan los primeros 72 bytes serían
/// equivalentes. Tampoco PBKDF2, que la constitución no acepta.
///
/// El registro almacenado incluye algoritmo y parámetros, de modo que subirlos más adelante
/// no invalide las cuentas existentes.
/// Formato: <c>$argon2id$v=19$m=19456,t=2,p=1$&lt;salt-b64&gt;$&lt;hash-b64&gt;</c>
/// </summary>
public interface IHasheadorContrasena
{
    string Hashear(string contrasena);
    bool Verificar(string contrasena, string registroAlmacenado);
}

public sealed class HasheadorContrasena : IHasheadorContrasena
{
    // Perfil de referencia de OWASP para Argon2id.
    private const int MemoriaKiB = 19 * 1024;
    private const int Iteraciones = 2;
    private const int Paralelismo = 1;
    private const int LargoSalt = 16;
    private const int LargoHash = 32;

    public string Hashear(string contrasena)
    {
        // Una contraseña vacía acá es un error de programación: la política (FR-037) la
        // rechaza antes de llegar. Fallar ruidosamente es preferible a guardar un hash de
        // cadena vacía.
        ArgumentException.ThrowIfNullOrEmpty(contrasena);

        var salt = RandomNumberGenerator.GetBytes(LargoSalt);
        var hash = Derivar(contrasena, salt, MemoriaKiB, Iteraciones, Paralelismo, LargoHash);

        return $"$argon2id$v=19$m={MemoriaKiB},t={Iteraciones},p={Paralelismo}$" +
               $"{Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verificar(string contrasena, string registroAlmacenado)
    {
        // Verificar recibe lo que el usuario haya tipeado, así que tiene que ser total:
        // nunca lanza. Una contraseña vacía no puede ser válida, porque la política exige
        // 8 caracteres como mínimo.
        if (string.IsNullOrEmpty(contrasena) || string.IsNullOrEmpty(registroAlmacenado))
        {
            return false;
        }

        var partes = registroAlmacenado.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length != 5 || partes[0] != "argon2id")
        {
            return false;
        }

        var parametros = partes[2].Split(',');
        if (parametros.Length != 3
            || !int.TryParse(parametros[0].AsSpan(2), out var memoria)
            || !int.TryParse(parametros[1].AsSpan(2), out var iteraciones)
            || !int.TryParse(parametros[2].AsSpan(2), out var paralelismo))
        {
            return false;
        }

        byte[] salt, esperado;
        try
        {
            salt = Convert.FromBase64String(partes[3]);
            esperado = Convert.FromBase64String(partes[4]);
        }
        catch (FormatException)
        {
            return false;
        }

        var candidato = Derivar(contrasena, salt, memoria, iteraciones, paralelismo, esperado.Length);

        // Comparación en tiempo constante: una comparación normal filtraría por tiempo
        // cuántos bytes iniciales coinciden.
        return CryptographicOperations.FixedTimeEquals(candidato, esperado);
    }

    private static byte[] Derivar(
        string contrasena, byte[] salt, int memoriaKiB, int iteraciones, int paralelismo, int largo)
    {
        // UTF-8 y no ASCII: una contraseña con acentos o emoji tiene que sobrevivir intacta.
        using var argon = new Argon2id(Encoding.UTF8.GetBytes(contrasena))
        {
            Salt = salt,
            MemorySize = memoriaKiB,
            Iterations = iteraciones,
            DegreeOfParallelism = paralelismo,
        };
        return argon.GetBytes(largo);
    }
}
