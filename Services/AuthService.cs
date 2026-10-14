using Gimnasio.Auth;
using Gimnasio.Dtos;
using Gimnasio.Enums;
using Gimnasio.Interfaces;
using Gimnasio.Models;
using GymApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gimnasio.Services
{
    public class AuthService : IAuthService
    {
        private readonly GimnasioDbContext _context;
        private readonly IJwtTokenService _jwt;
        private readonly JwtSettings _settings;

        public AuthService(GimnasioDbContext context, IJwtTokenService jwt, IOptions<JwtSettings> settings)
        {
            _context = context;
            _jwt = jwt;
            _settings = settings.Value;
        }

        public async Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> RegistrarAsync(RegistroDto dto)
        {
            var email = dto.Email.Trim().ToLowerInvariant();

            if (await _context.Usuarios.AnyAsync(u => u.Email == email))
                return (false, "Ya existe un usuario con ese email", null);

            if (await _context.Usuarios.AnyAsync(u => u.Matricula == dto.Matricula))
                return (false, "Ya existe un usuario con esa matrícula", null);

            // El primer usuario registrado en una BD vacía se convierte en Admin automáticamente;
            // es el único mecanismo de arranque, no hay invitaciones ni promoción por API.
            var esPrimerUsuario = !await _context.Usuarios.AnyAsync();

            var usuario = new Usuario
            {
                Matricula = dto.Matricula.Trim(),
                Nombre = dto.Nombre.Trim(),
                Telefono = dto.Telefono?.Trim(),
                Email = email,
                PasswordHash = PasswordHasher.Hash(dto.Password),
                Rol = esPrimerUsuario ? Rol.Admin : Rol.Socio
            };

            _context.Usuarios.Add(usuario);
            await _context.SaveChangesAsync();

            return (true, "Usuario registrado", await GenerarRespuestaAsync(usuario));
        }

        public async Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> LoginAsync(LoginDto dto)
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email);

            if (usuario == null || !PasswordHasher.Verificar(dto.Password, usuario.PasswordHash))
                return (false, "Credenciales no válidas", null);

            return (true, "Login correcto", await GenerarRespuestaAsync(usuario));
        }

        public async Task<(bool Success, string Message, AuthRespuestaDto? Respuesta)> RefrescarAsync(string refreshToken)
        {
            var hash = RefreshTokenGenerator.Hash(refreshToken);
            var ahora = DateTime.Now;

            var existente = await _context.RefreshTokens
                .Include(rt => rt.Usuario)
                .FirstOrDefaultAsync(rt => rt.TokenHash == hash);

            if (existente == null || existente.FechaRevocacion != null || existente.FechaExpiracion <= ahora)
                return (false, "Refresh token no válido o expirado", null);

            // Rotación: el token usado se revoca y se emite uno nuevo; si alguien reutiliza
            // un token ya rotado, la siguiente llamada falla por FechaRevocacion != null.
            existente.FechaRevocacion = ahora;

            return (true, "Token renovado", await GenerarRespuestaAsync(existente.Usuario));
        }

        public async Task<(bool Success, string Message)> CerrarSesionAsync(string refreshToken)
        {
            var hash = RefreshTokenGenerator.Hash(refreshToken);
            var existente = await _context.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash);

            if (existente == null || existente.FechaRevocacion != null)
                return (false, "Refresh token no encontrado");

            existente.FechaRevocacion = DateTime.Now;
            await _context.SaveChangesAsync();
            return (true, "Sesión cerrada");
        }

        private async Task<AuthRespuestaDto> GenerarRespuestaAsync(Usuario usuario)
        {
            var (token, expiraEn) = _jwt.GenerarToken(usuario);
            var refreshTokenCrudo = RefreshTokenGenerator.GenerarToken();

            _context.RefreshTokens.Add(new RefreshToken
            {
                UsuarioId = usuario.Id,
                TokenHash = RefreshTokenGenerator.Hash(refreshTokenCrudo),
                FechaCreacion = DateTime.Now,
                FechaExpiracion = DateTime.Now.AddDays(_settings.DiasExpiracionRefreshToken)
            });
            await _context.SaveChangesAsync();

            return new AuthRespuestaDto { Token = token, ExpiraEn = expiraEn, RefreshToken = refreshTokenCrudo };
        }
    }
}
