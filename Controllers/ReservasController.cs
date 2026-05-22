using Gimnasio.Dtos;
using Gimnasio.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Gimnasio.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ReservasController: ControllerBase
    {
        private readonly IReservaService _reservaService;

        public ReservasController(IReservaService reservaService)
        {
            _reservaService = reservaService;
        }

        [HttpPost("crear")]
        public async Task<IActionResult> CrearReserva([FromBody] ReservaDto dto)
        {
            if (dto == null || dto.UsuarioId <= 0 || dto.ClaseId <= 0) return BadRequest(new { mensaje = "Datos proporcionados no válidos" });
            
            var (success, message) = await _reservaService.CrearReservaAsync(dto.UsuarioId, dto.ClaseId);

            if (!success) return BadRequest(new { mensaje = message });

            return Ok(new { mensaje = message });

        }

        [HttpPost("cancelar")]
        public async Task<IActionResult> CancelarReserva([FromBody] ReservaDto dto)
        {
            if (dto == null || dto.ReservaId <= 0) return BadRequest(new { mensaje = "No se han encontrado reservas" });

            var (success, message) = await _reservaService.CancelarReservaAsync(dto.ReservaId);

            if (!success) return BadRequest(new { mensaje = message });

            return Ok(new { mensaje = message });
        }
    }

}
