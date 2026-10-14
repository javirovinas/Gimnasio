namespace Gimnasio.Dtos
{
    public class AuthRespuestaDto
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiraEn { get; set; }
        public string RefreshToken { get; set; } = string.Empty;
    }
}
