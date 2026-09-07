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
            return Ok(clases.Select(ProyectarConAforo));
        }

        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] bool soloFuturas = true)
        {
            var clases = await _claseService.ListarAsync(soloFuturas);
            return Ok(clases.Select(ProyectarConAforo));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Obtener(int id)
        {
            var clase = await _claseService.ObtenerAsync(id);
            return clase == null ? NotFound() : Ok(ProyectarConAforo(clase));
        }

        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] CrearClaseDto dto)
        {
            var clase = await _claseService.CrearAsync(dto);
            return CreatedAtAction(nameof(Obtener), new { id = clase.Id }, ProyectarConAforo(clase));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarClaseDto dto)
        {
            var (success, message) = await _claseService.ActualizarAsync(id, dto);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Eliminar(int id)
        {
            var (success, message) = await _claseService.EliminarAsync(id);
            if (!success) return BadRequest(new { mensaje = message });
            return Ok(new { mensaje = message });
        }

        private static object ProyectarConAforo(Models.Clase c)
        {
            int ocupadas = c.Reservas.Count(r => r.EstadoReserva == EstadoReserva.Activa);
            return new
            {
                c.Id,
                c.FechaHora,
                c.AforoMaximo,
                PlazasOcupadas = ocupadas,
                PlazasDisponibles = c.AforoMaximo - ocupadas
            };
        }
    }
}
