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
    public class UsuariosController : ControllerBase
    {
        private readonly IUsuarioService _usuarioService;

        public UsuariosController(IUsuarioService usuarioService)
        {
            _usuarioService = usuarioService;
        }

        [HttpGet("me")]
        public async Task<IActionResult> MiPerfil()
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();

            var perfil = await _usuarioService.GetPerfilUsuarioAsync(usuarioId.Value);
            return perfil == null ? NotFound() : Ok(perfil);
        }

        [HttpPut("me")]
        public async Task<IActionResult> ActualizarMiPerfil([FromBody] ActualizarPerfilDto dto)
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();

            var (success, message) = await _usuarioService.ActualizarPerfilAsync(usuarioId.Value, dto);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpDelete("me")]
        public async Task<IActionResult> EliminarMiCuenta()
        {
            var usuarioId = User.GetUsuarioId();
            if (usuarioId is null) return Unauthorized();

            var (success, message) = await _usuarioService.EliminarAsync(usuarioId.Value);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpGet]
        [Authorize(Roles = nameof(Rol.Admin))]
        public async Task<IActionResult> Listar()
        {
            return Ok(await _usuarioService.ListarAsync());
        }

        [HttpGet("{id:int}")]
        [Authorize(Roles = nameof(Rol.Admin))]
        public async Task<IActionResult> Obtener(int id)
        {
            var perfil = await _usuarioService.GetPerfilUsuarioAsync(id);
            return perfil == null ? NotFound() : Ok(perfil);
        }
    }
}
