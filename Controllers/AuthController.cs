using Gimnasio.Dtos;
using Gimnasio.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gimnasio.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [AllowAnonymous]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("registro")]
        public async Task<IActionResult> Registro([FromBody] RegistroDto dto)
        {
            var (success, message, respuesta) = await _authService.RegistrarAsync(dto);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(respuesta);
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            var (success, message, respuesta) = await _authService.LoginAsync(dto);
            if (!success) return Unauthorized(new { mensaje = message });
            return Ok(respuesta);
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refrescar([FromBody] RefreshTokenDto dto)
        {
            var (success, message, respuesta) = await _authService.RefrescarAsync(dto.RefreshToken);
            if (!success) return Unauthorized(new { mensaje = message });
            return Ok(respuesta);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] RefreshTokenDto dto)
        {
            var (success, message) = await _authService.CerrarSesionAsync(dto.RefreshToken);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }
    }
}
