using Gimnasio.Dtos;
using Gimnasio.Enums;
using Gimnasio.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gimnasio.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ClasesController : ControllerBase
    {
        private readonly IReservaService _reservaService;
        private readonly IClaseService _claseService;

        public ClasesController(IReservaService reservaService, IClaseService claseService)
        {
            _reservaService = reservaService;
            _claseService = claseService;
        }

        [HttpGet("calendario")]
        public async Task<IActionResult> ObtenerCalendario([FromQuery] RangoFechaDto rango)
        {
            if (rango.FechaFin < rango.FechaInicio)
                return BadRequest(new { mensaje = "El rango de fechas no es válido" });

            var clases = await _reservaService.ObtenerClasesPorRangoAsync(rango.FechaInicio, rango.FechaFin);
            return Ok(clases);
        }

        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] bool soloFuturas = true)
        {
            return Ok(await _claseService.ListarAsync(soloFuturas));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Obtener(int id)
        {
            var clase = await _claseService.ObtenerAsync(id);
            return clase == null ? NotFound() : Ok(clase);
        }

        [HttpPost]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Crear([FromBody] CrearClaseDto dto)
        {
            var (success, message, clase) = await _claseService.CrearAsync(dto);
            if (!success) return BadRequest(new { mensaje = message });
            return CreatedAtAction(nameof(Obtener), new { id = clase!.Id }, clase);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarClaseDto dto)
        {
            var (success, message) = await _claseService.ActualizarAsync(id, dto);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = RolesGestion.AdminOProfesor)]
        public async Task<IActionResult> Eliminar(int id)
        {
            var (success, message) = await _claseService.EliminarAsync(id);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }
    }
}
