using System.Security.Cryptography;

namespace Gimnasio.Auth
{
    /// <summary>
    /// Hash de contraseñas con PBKDF2 (HMAC-SHA256). Sin dependencias externas.
    /// Formato almacenado: {iteraciones}.{saltBase64}.{hashBase64}
    /// </summary>
    public static class PasswordHasher
    {
        private const int Iteraciones = 100_000;
        private const int TamanoSalt = 16;   // 128 bits
        private const int TamanoHash = 32;   // 256 bits

        public static string Hash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(TamanoSalt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iteraciones, HashAlgorithmName.SHA256, TamanoHash);
            return $"{Iteraciones}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
        }

        public static bool Verificar(string password, string hashAlmacenado)
        {
            var partes = hashAlmacenado.Split('.', 3);
            if (partes.Length != 3 || !int.TryParse(partes[0], out int iteraciones)) return false;

            byte[] salt = Convert.FromBase64String(partes[1]);
            byte[] esperado = Convert.FromBase64String(partes[2]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iteraciones, HashAlgorithmName.SHA256, esperado.Length);

            return CryptographicOperations.FixedTimeEquals(actual, esperado);
        }
    }
}
