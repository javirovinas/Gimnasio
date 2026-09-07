# CLAUDE.md

Guía para trabajar en este repositorio. Está en español porque el dominio y el código lo están.

## Qué es

API REST en **ASP.NET Core (net10.0)** para gestionar un gimnasio: reservas de clases, aforos,
membresías y bonos. Persistencia en **PostgreSQL** con **EF Core (Npgsql)**. Autenticación
**JWT** (hash de contraseñas PBKDF2). Tareas programadas con **Coravel**. **Swagger** solo en
Development. Tests con **xUnit** + EF Core InMemory en `Gimnasio.Tests/`.

## Comandos

```bash
dotnet build Gimnasio.slnx                       # API + tests
dotnet run --project Gimnasio.csproj             # https://localhost:7050/swagger
dotnet test Gimnasio.Tests/Gimnasio.Tests.csproj

# Migraciones EF Core
dotnet ef migrations add <Nombre> --project Gimnasio.csproj
dotnet ef database update --project Gimnasio.csproj
```

**Versión:** `net10.0` es la última LTS de .NET (soporte hasta nov. 2028). No hay `global.json`.

**Secretos (no versionados):** `appsettings.json` solo tiene marcadores. En desarrollo se leen de
user secrets; en producción, de variables de entorno (`ConnectionStrings__DefaultConnection`,
`Jwt__Key`). El arranque falla si `Jwt:Key` no está o mide <32 caracteres.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=GymManagementDb;Username=gym_admin;Password=..."
dotnet user-secrets set "Jwt:Key" "<clave aleatoria >=32 chars>"
```

**Nota:** hay datos de prueba en la BD de desarrollo (`ana@test.com` / `clave1234`, una clase de
dic. 2026, una membresía). Bórralos o recrea la BD si molestan.

## Arquitectura

Flujo por capas: **Controller → Service (interfaz en `Interfaces/`) → `GimnasioDbContext`**.
Los servicios se registran en `Program.cs` con `AddScoped` (`IJwtTokenService` es singleton).

| Carpeta | Contenido |
|---|---|
| `Models/` | Entidades EF (`BaseEntity` da el `Id`). `Usuario` tiene `PasswordHash` con `[JsonIgnore]`. |
| `Enums/` | `EstadoReserva`, `TipoCreditoUsado` (incluye `Ninguno`), `NombreMembresia` (con `[Description]`). |
| `Auth/` | `PasswordHasher` (PBKDF2), `JwtTokenService`, `JwtSettings`. |
| `Extensions/` | `EnumExtensions.GetDescription()` (solo para mostrar); `ClaimsPrincipalExtensions.GetUsuarioId()` lee el claim `sub`. |
| `DbContext/` | `GimnasioDbContext`. Enums de negocio → `HasConversion<string>()`. Todas las fechas → `timestamp without time zone` (convención en `ConfigureConventions`). Índices únicos en `Usuario.Email` y `Matricula`. |
| `Services/` | `AuthService`, `ReservaService`, `UsuarioService`, `ClaseService`, `MembresiaService`, `BonoService`. |
| `Controllers/` | `AuthController` (`[AllowAnonymous]`); el resto `[Authorize]`: `Reservas`, `Clases`, `Usuarios`, `Membresias`, `Bonos`. |
| `Tasks/` | `AperturaCalendarioTask` (Coravel): crea las clases de la semana siguiente. Viernes 00:00. |
| `Dtos/` | Un archivo por entidad; DTOs de request con data annotations. |
| `Migrations/` | `Initial`, `AgregarTablaUsuarios`, `RefactorPersistenciaYAuth`. |

### Modelo de dominio

- **Usuario** 1—1 **Membresia**, 1—N **Reserva**, 1—N **Bono** (todas con FK y navegación).
- **Membresia**: `EsIlimitada`, `NombreMembresia`, créditos y fechas por periodo. Único campo de
  créditos que cuenta (`Usuario.CreditosDisponibles` se eliminó).
- **Bono**: paquete de sesiones con caducidad.
- **Clase**: `FechaHora`, `AforoMaximo`, N **Reserva**.
- **Reserva**: `EstadoReserva` y `TipoCreditoUsado` son **enums** persistidos como texto (`varchar(32)`).

### Reglas de negocio (en `ReservaService`)

- **Crear reserva**: transacción + `SELECT ... FOR UPDATE` sobre la clase → valida clase no pasada →
  aforo → sin duplicada → resuelve crédito: ilimitada (máx. 1 clase/día) › créditos de membresía › bono.
- **Cancelar reserva**: solo la propia (`userId` del token). ≥8 h → `Cancelada_A_Tiempo` + crédito;
  30 min–8 h → `Cancelada_Tarde` + crédito; <30 min → `Penalizada`, pierde el crédito.

## Convenciones

- Nombres de dominio en español; el `UsuarioId` sale **siempre del claim `sub`**, nunca del body.
- Los servicios devuelven `(bool Success, string Message[, T])`; el controller mapea a `Ok`/`BadRequest`/
  `Unauthorized` con `new { mensaje }`.
- Enums en JSON: nombres, no ordinales (`JsonStringEnumConverter` global).
- Todas las fechas son hora local / `timestamp without time zone`. **No hay manejo de zona horaria.**

## Problemas conocidos / backlog

Orden aproximado de prioridad. Ver el detalle en el historial de la conversación que generó este archivo.

### Bloqueante
1. ~~**La solución no compila.**~~ **Resuelto.** `Gimnasio.Client` era un proyecto .NET Framework
   4.7.2 (`Exe`) **sin archivos `.cs`** → `error CS5001`. Se quitó de `Gimnasio.slnx` y se borró la
   carpeta. `dotnet build Gimnasio.slnx` pasa.

### Bugs de lógica en `ReservaService.CrearReservaAsync` — ~~2 a 7~~ **Resueltos**
2. ~~Filtro de membresía invertido~~ → ahora `FechaInicioPeriodo <= now && FechaFinPeriodo >= now`.
3. ~~Tipo de crédito mal etiquetado~~ → la rama de créditos de membresía asigna
   `TipoCreditoUsado.Membresia`; `DevolverCreditoAsync` ya reembolsa correctamente.
4. ~~"Una clase por día" comparaba `FechaReserva`~~ → ahora comprueba si el usuario tiene otra
   reserva activa en una clase del **mismo día** (`r.Clase.FechaHora` en el rango `[inicioDia, finDia)`).
5. ~~No validaba clase pasada~~ → rechaza si `clase.FechaHora <= now`.
6. ~~Condición de carrera en el aforo~~ → `BeginTransactionAsync` + `SELECT ... FOR UPDATE` sobre la
   fila de `Clases` (bloqueo pesimista) antes de contar plazas e insertar.
7. ~~`TipoCreditoUsado.Membresía` con tilde~~ → renombrado a `Membresia` (sigue persistiéndose como
   string; la conversión con `HasConversion` queda en el punto 15).

### ~~Puntos 8 a 24~~ — **Resueltos**
8. ~~`UsuarioService` sin registrar / sin controller~~ → registrado en DI; `UsuariosController` con
   `me` (GET/PUT/DELETE), `GET /api/usuarios`, `GET /api/usuarios/{id}`.
9. ~~Sin endpoints de alta~~ → CRUD en `Clases`, `Membresias`, `Bonos`; alta de `Usuario` vía
   `/api/auth/registro`; `GET /api/reservas/mis-reservas`.
10. ~~`GET` + `[FromBody]`~~ → `calendario` usa `[FromQuery] RangoFechaDto`.
11. ~~Typo `Sucess`~~ → `Success` en toda la interfaz. `CancelarReservaAsync` ahora recibe `userId`
    y comprueba propiedad.
12. ~~Sin autenticación~~ → JWT Bearer (HS256), `PasswordHasher` PBKDF2, `AuthController`
    (`registro`/`login`), todo lo demás `[Authorize]`, `UsuarioId` desde el claim `sub`.
13. ~~Password en `appsettings.json`~~ → user secrets / env vars; `appsettings.json` con `CHANGE_ME`.
14. ~~`Microsoft.OpenApi` vulnerable~~ → `Swashbuckle.AspNetCore` 10.2.3 (arrastra OpenApi parcheado).
15. ~~Enums como `.GetDescription()`~~ → `HasConversion<string>()` para `EstadoReserva`,
    `TipoCreditoUsado`, `NombreMembresia`. Modelo con propiedades tipadas.
16. ~~`Bono` sin FK~~ → navegación `Bono.Usuario` + `Usuario.Bonos` + FK/índice.
17. ~~Créditos duplicados~~ → `Usuario.CreditosDisponibles` eliminado; manda `Membresia.CreditosDisponibles`.
18. ~~Fechas inconsistentes~~ → convención global `timestamp without time zone`. **Decisión:**
    hora local, sin tz-aware (las clases son horario de pared del gimnasio). Migrar a un modelo
    con zona horaria sigue pendiente si se quiere multi-sede.
19. ~~Restos de plantilla~~ → `WeatherForecast.cs` y `Gimnasio.http` borrados.
20. ~~README vacío~~ → `README.md` con setup, auth y endpoints.
21. ~~Sin CI~~ → `.github/workflows/ci.yml` (build + test en push/PR a `master`).
22. ~~Sin tests~~ → `Gimnasio.Tests/` (xUnit): `PasswordHasher` y cancelación/devolución de crédito
    de `ReservaService` (12 tests, InMemory). `CrearReservaAsync` necesita Postgres por el
    `FOR UPDATE`, no cubierto.
23. ~~Warnings `CS8618`~~ → `required` / `string?` / `= null!` según el caso. Build sin warnings.
24. ~~`NombreMembresia` sin `[Description]`~~ → descripciones en español en cada miembro.

## Pendiente real (no eran bugs)

- **Autorización por rol** (admin vs. socio): hoy cualquier autenticado puede crear clases,
  membresías, bonos y listar usuarios.
- **Manejo de zona horaria** si el negocio deja de ser mono-sede.
- **Refresh tokens** / expiración configurable por cliente.
- **Cobertura de integración** de `CrearReservaAsync` (Testcontainers con Postgres).
- Respuestas de CRUD que devuelven entidades EF crudas (`Membresia`, `Bono`, `Clase`) en vez de DTOs.
- El `ALTER COLUMN` de `NombreMembresia` int→texto en `RefactorPersistenciaYAuth` no convierte
  datos preexistentes (asume BD vacía).
