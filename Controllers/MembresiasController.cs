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
    public class MembresiasController : ControllerBase
    {
        private readonly IMembresiaService _membresiaService;

        public MembresiasController(IMembresiaService membresiaService)
        {
            _membresiaService = membresiaService;
        }

        [HttpGet("usuario/{usuarioId:int}")]
        public async Task<IActionResult> ObtenerPorUsuario(int usuarioId)
        {
            if (!User.EsPropioOGestor(usuarioId)) return Forbid();

            var membresia = await _membresiaService.ObtenerPorUsuarioAsync(usuarioId);
            return membresia == null ? NotFound() : Ok(membresia);
        }

        [HttpPost]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Crear([FromBody] CrearMembresiaDto dto)
        {
            var (success, message, membresia) = await _membresiaService.CrearAsync(dto);
            if (!success) return BadRequest(new { mensaje = message });
            return CreatedAtAction(nameof(ObtenerPorUsuario), new { usuarioId = dto.UsuarioId }, membresia);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarMembresiaDto dto)
        {
            var (success, message) = await _membresiaService.ActualizarAsync(id, dto);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Eliminar(int id)
        {
            var (success, message) = await _membresiaService.EliminarAsync(id);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }
    }
}
