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
    public class BonosController : ControllerBase
    {
        private readonly IBonoService _bonoService;

        public BonosController(IBonoService bonoService)
        {
            _bonoService = bonoService;
        }

        [HttpGet("mis-bonos")]
        public async Task<IActionResult> MisBonos()
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();
            return Ok(await _bonoService.ListarPorUsuarioAsync(usuarioId.Value));
        }

        [HttpGet("usuario/{usuarioId:int}")]
        public async Task<IActionResult> PorUsuario(int usuarioId)
        {
            if (!User.EsPropioOGestor(usuarioId)) return Forbid();

            return Ok(await _bonoService.ListarPorUsuarioAsync(usuarioId));
        }

        [HttpPost]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Crear([FromBody] CrearBonoDto dto)
        {
            var (success, message, bono) = await _bonoService.CrearAsync(dto);
            if (!success) return BadRequest(new { mensaje = message });
            return CreatedAtAction(nameof(PorUsuario), new { usuarioId = dto.UsuarioId }, bono);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarBonoDto dto)
        {
            var (success, message) = await _bonoService.ActualizarAsync(id, dto);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Eliminar(int id)
        {
            var (success, message) = await _bonoService.EliminarAsync(id);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }
    }
}
