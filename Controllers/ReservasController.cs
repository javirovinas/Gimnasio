using Gimnasio.Dtos;
using Gimnasio.Enums;
using Gimnasio.Extensions;
using Gimnasio.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gimnasio.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ReservasController : ControllerBase
    {
        private readonly IReservaService _reservaService;

        public ReservasController(IReservaService reservaService)
        {
            _reservaService = reservaService;
        }

        [HttpGet("mis-reservas")]
        public async Task<IActionResult> MisReservas()
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();

            return Ok(await _reservaService.ObtenerReservasUsuarioAsync(usuarioId.Value));
        }

        [HttpGet("usuario/{usuarioId:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> PorUsuario(int usuarioId)
        {
            return Ok(await _reservaService.ObtenerReservasUsuarioAsync(usuarioId));
        }

        [HttpPost]
        public async Task<IActionResult> CrearReserva([FromBody] CrearReservaDto dto)
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();

            var (success, message) = await _reservaService.CrearReservaAsync(usuarioId.Value, dto.ClaseId);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpPost("{id:int}/cancelar")]
        public async Task<IActionResult> CancelarReserva(int id)
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();

            bool esGestor = User.IsInRole(nameof(Rol.Admin)) || User.IsInRole(nameof(Rol.Profesor));
            var (success, message) = await _reservaService.CancelarReservaAsync(id, usuarioId.Value, esGestor);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }
    }
}
