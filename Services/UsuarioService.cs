using Gimnasio.Dtos;
using Gimnasio.Extensions;
using Gimnasio.Interfaces;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class UsuarioService : IUsuarioService
    {
        private readonly GimnasioDbContext _context;

        public UsuarioService(GimnasioDbContext context)
        {
            _context = context;
        }

        public async Task<PerfilUsuarioDto?> GetPerfilUsuarioAsync(int usuarioId)
        {
            var usuario = await _context.Usuarios
                .Include(u => u.Membresia)
                .FirstOrDefaultAsync(u => u.Id == usuarioId);

            return usuario == null ? null : MapPerfil(usuario);
        }

        public async Task<IEnumerable<PerfilUsuarioDto>> ListarAsync()
        {
            var usuarios = await _context.Usuarios
                .Include(u => u.Membresia)
                .OrderBy(u => u.Nombre)
                .ToListAsync();

            return usuarios.Select(MapPerfil);
        }

        public async Task<(bool Success, string Message)> ActualizarPerfilAsync(int usuarioId, ActualizarPerfilDto dto)
        {
            var usuario = await _context.Usuarios.FindAsync(usuarioId);
            if (usuario == null) return (false, "Usuario no encontrado");

            if (!string.IsNullOrWhiteSpace(dto.Nombre)) usuario.Nombre = dto.Nombre.Trim();
            if (dto.Telefono != null) usuario.Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim();

            await _context.SaveChangesAsync();
            return (true, "Perfil actualizado");
        }

        public async Task<(bool Success, string Message)> EliminarAsync(int usuarioId)
        {
            var usuario = await _context.Usuarios.FindAsync(usuarioId);
            if (usuario == null) return (false, "Usuario no encontrado");

            _context.Usuarios.Remove(usuario);
            await _context.SaveChangesAsync();
            return (true, "Usuario eliminado");
        }

        private static PerfilUsuarioDto MapPerfil(Models.Usuario usuario) => new()
        {
            Id = usuario.Id,
            Matricula = usuario.Matricula,
            Nombre = usuario.Nombre,
            Telefono = usuario.Telefono,
            Email = usuario.Email,
            Rol = usuario.Rol.ToString(),
            TipoMembresia = usuario.Membresia?.NombreMembresia.GetDescription(),
            CreditosDisponibles = usuario.Membresia?.CreditosDisponibles ?? 0,
            VencimientoMembresia = usuario.Membresia?.FechaFinPeriodo
        };
    }
}
