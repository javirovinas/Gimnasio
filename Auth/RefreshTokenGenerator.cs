using System.Security.Cryptography;
using System.Text;

namespace Gimnasio.Auth
{
    /// <summary>
    /// Genera el valor de refresh token que se entrega al cliente y calcula el hash que se
    /// guarda en BD. A diferencia de PasswordHasher, aquí el hash debe ser determinista
    /// (sin salt) para poder buscar el token por igualdad al refrescar.
    /// </summary>
    public static class RefreshTokenGenerator
    {
        public static string GenerarToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        public static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
