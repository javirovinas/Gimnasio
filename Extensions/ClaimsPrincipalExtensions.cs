using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Gimnasio.Enums;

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

        /// <summary>
        /// Permite el acceso si el usuario autenticado es Admin o si el recurso es suyo
        /// (mismo usuarioId). Para rutas tipo /usuario/{usuarioId} donde cualquier socio
        /// podría pedir datos de otro si no se comprobara.
        /// </summary>
        public static bool EsPropioOAdmin(this ClaimsPrincipal principal, int usuarioId) =>
            principal.IsInRole(nameof(Rol.Admin)) || principal.GetUsuarioId() == usuarioId;
    }
}
