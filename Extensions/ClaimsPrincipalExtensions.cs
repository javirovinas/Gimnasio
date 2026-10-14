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
        /// Permite el acceso si el usuario autenticado es Admin/Profesor (gestionan a
        /// cualquier socio) o si el recurso es suyo (mismo usuarioId). Para rutas tipo
        /// /usuario/{usuarioId} donde un socio solo debería poder pedir sus propios datos.
        /// </summary>
        public static bool EsPropioOGestor(this ClaimsPrincipal principal, int usuarioId) =>
            principal.IsInRole(nameof(Rol.Admin)) || principal.IsInRole(nameof(Rol.Profesor)) || principal.GetUsuarioId() == usuarioId;
    }
}
