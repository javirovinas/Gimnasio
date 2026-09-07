using Gimnasio.Auth;
using Gimnasio.Dtos;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;

namespace Gimnasio.Services
{
    public class AuthService : IAuthService
    {
        private readonly GimnasioDbContext _context;
        private readonly IJwtTokenService _jwt;

        public AuthService(GimnasioDbContext context, IJwtTokenService jwt)
        {
            _context = context;
            _jwt = jwt;
        }

        public async Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> RegistrarAsync(RegistroDto dto)
        {
            var email = dto.Email.Trim().ToLowerInvariant();

            if (await _context.Usuarios.AnyAsync(u => u.Email == email))
                return (false, "Ya existe un usuario con ese email", null);

            if (await _context.Usuarios.AnyAsync(u => u.Matricula == dto.Matricula))
                return (false, "Ya existe un usuario con esa matrícula", null);

            var usuario = new Usuario
            {
                Matricula = dto.Matricula.Trim(),
                Nombre = dto.Nombre.Trim(),
                Telefono = dto.Telefono?.Trim(),
                Email = email,
                PasswordHash = PasswordHasher.Hash(dto.Password)
            };

            _context.Usuarios.Add(usuario);
            await _context.SaveChangesAsync();

            var (token, expiraEn) = _jwt.GenerarToken(usuario);
            return (true, "Usuario registrado", new AuthRespuestaDto { Token = token, ExpiraEn = expiraEn });
        }

        public async Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> LoginAsync(LoginDto dto)
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email);

            if (usuario == null || !PasswordHasher.Verificar(dto.Password, usuario.PasswordHash))
                return (false, "Credenciales no válidas", null);

            var (token, expiraEn) = _jwt.GenerarToken(usuario);
            return (true, "Login correcto", new AuthRespuestaDto { Token = token, ExpiraEn = expiraEn });
        }
    }
}
