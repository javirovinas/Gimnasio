using Gimnasio.Dtos;
using Gimnasio.Enums;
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
                .Include(u => u.Membresias)
                .FirstOrDefaultAsync(u => u.Id == usuarioId);

            return usuario == null ? null : MapPerfil(usuario);
        }

        public async Task<IEnumerable<PerfilUsuarioDto>> ListarAsync(Rol? filtroRol = null)
        {
            var query = _context.Usuarios.Include(u => u.Membresias).AsQueryable();
            if (filtroRol is { } rol) query = query.Where(u => u.Rol == rol);

            var usuarios = await query.OrderBy(u => u.Nombre).ToListAsync();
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

            // Protege los perfiles de Profesor y Admin: hay que revocarles el rol (dejarlos
            // Socio) antes de poder borrarlos, sea quien sea quien intente borrar.
            if (usuario.Rol != Rol.Socio)
                return (false, "No se puede eliminar un perfil de administrador o profesor; revoca primero ese rol");

            _context.Usuarios.Remove(usuario);
            await _context.SaveChangesAsync();
            return (true, "Usuario eliminado");
        }

        public async Task<(bool Success, string Message)> CambiarRolAsync(int usuarioId, Rol nuevoRol)
        {
            var usuario = await _context.Usuarios.FindAsync(usuarioId);
            if (usuario == null) return (false, "Usuario no encontrado");

            if (usuario.Rol == Rol.Admin && nuevoRol != Rol.Admin)
            {
                var totalAdmins = await _context.Usuarios.CountAsync(u => u.Rol == Rol.Admin);
                if (totalAdmins <= 1) return (false, "No puedes quitar el rol al último administrador");
            }

            usuario.Rol = nuevoRol;
            await _context.SaveChangesAsync();
            return (true, "Rol actualizado");
        }

        private static PerfilUsuarioDto MapPerfil(Models.Usuario usuario)
        {
            var actual = ColaCreditos.MembresiaActual(usuario.Membresias, DateTime.Now);
            var renovacion = ColaCreditos.Renovacion(usuario.Membresias, DateTime.Now);
            return new()
            {
                Id = usuario.Id,
                Matricula = usuario.Matricula,
                Nombre = usuario.Nombre,
                Telefono = usuario.Telefono,
                Email = usuario.Email,
                Rol = usuario.Rol.ToString(),
                TipoMembresia = actual?.NombreMembresia.GetDescription(),
                CreditosDisponibles = actual?.CreditosDisponibles ?? 0,
                VencimientoMembresia = actual?.FechaFinPeriodo,
                TipoRenovacion = renovacion?.NombreMembresia.GetDescription(),
                InicioRenovacion = renovacion?.FechaInicioPeriodo
            };
        }
    }
}
