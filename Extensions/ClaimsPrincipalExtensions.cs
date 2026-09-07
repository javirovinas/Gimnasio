using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

namespace Gimnasio.Extensions
{
    public static class ClaimsPrincipalExtensions
    {
        /// <summary>
        /// Id del usuario autenticado a partir del claim "sub" del JWT.
        /// Devuelve null si no hay usuario autenticado o el claim no es válido.
        /// </summary>
        public static int? GetUsuarioId(this ClaimsPrincipal principal)
        {
            var valor = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
                        ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

            return int.TryParse(valor, out int id) ? id : null;
        }
    }
}
