namespace Gimnasio.Auth
{
    public class JwtSettings
    {
        public const string SeccionConfig = "Jwt";

        public string Key { get; set; } = string.Empty;
        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;
        public int MinutosExpiracion { get; set; } = 60;
        public int DiasExpiracionRefreshToken { get; set; } = 30;
    }
}
