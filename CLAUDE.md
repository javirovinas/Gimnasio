# CLAUDE.md

Guía para trabajar en este repositorio. Está en español porque el dominio y el código lo están.

## Qué es

API REST en **ASP.NET Core (net10.0)** para gestionar un gimnasio: reservas de clases, aforos,
membresías y bonos. Persistencia en **PostgreSQL** con **EF Core (Npgsql)**. Autenticación
**JWT** con refresh tokens rotativos (hash de contraseñas PBKDF2). Tareas programadas con
**Coravel**. **Swagger** solo en Development. Tests con **xUnit**: unitarios con EF Core
InMemory y de integración con **Testcontainers** (Postgres real) en `Gimnasio.Tests/`.

## Comandos

```bash
dotnet build Gimnasio.slnx                       # API + tests
dotnet run --project Gimnasio.csproj             # https://localhost:7050/swagger
dotnet test Gimnasio.Tests/Gimnasio.Tests.csproj # requiere Docker (tests de integración)

# Migraciones EF Core
dotnet ef migrations add <Nombre> --project Gimnasio.csproj
dotnet ef database update --project Gimnasio.csproj
```

**Versión:** `net10.0` es la última LTS de .NET (soporte hasta nov. 2028). No hay `global.json`.

**Advertencia de EF Core (falso positivo conocido):** con enums + `HasConversion<string>()`,
`dotnet ef database update` puede fallar con `PendingModelChangesWarning` aunque no haya ningún
cambio real (comprobado generando una migración de prueba: sale vacía). Se suprime ese evento
concreto en `Program.cs` (`ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))`)
y en `PostgresFixture` de los tests de integración. Si en el futuro hace falta depurarlo: generar
una migración y mirar si tiene operaciones reales antes de asumir que el aviso es legítimo.

**Secretos (no versionados):** `appsettings.json` solo tiene marcadores. En desarrollo se leen de
user secrets; en producción, de variables de entorno (`ConnectionStrings__DefaultConnection`,
`Jwt__Key`). El arranque falla si `Jwt:Key` no está o mide <32 caracteres.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=GymManagementDb;Username=gym_admin;Password=..."
dotnet user-secrets set "Jwt:Key" "<clave aleatoria >=32 chars>"
```

**Nota:** hay datos de prueba en la BD de desarrollo (`ana@test.com` / `clave1234`, ahora **Admin**
por ser el primer usuario registrado; una clase de dic. 2026; una membresía). Bórralos o recrea la
BD si molestan.

## Arquitectura

Flujo por capas: **Controller → Service (interfaz en `Interfaces/`) → `GimnasioDbContext`**.
Los servicios se registran en `Program.cs` con `AddScoped` (`IJwtTokenService` es singleton).

| Carpeta | Contenido |
|---|---|
| `Models/` | Entidades EF (`BaseEntity` da el `Id`). `Usuario` tiene `PasswordHash` con `[JsonIgnore]`, `Rol` y la colección `RefreshTokens`. |
| `Enums/` | `EstadoReserva`, `TipoCreditoUsado` (incluye `Ninguno`), `NombreMembresia` (con `[Description]`), `Rol` (`Socio`/`Admin`). |
| `Auth/` | `PasswordHasher` (PBKDF2), `JwtTokenService` (mete el claim `ClaimTypes.Role`), `JwtSettings`, `RefreshTokenGenerator` (token crudo + hash SHA-256). |
| `Extensions/` | `EnumExtensions.GetDescription()` (solo para mostrar); `ClaimsPrincipalExtensions.GetUsuarioId()` lee el claim `sub`; `.EsPropioOAdmin(usuarioId)` para rutas `/usuario/{usuarioId}`. |
| `DbContext/` | `GimnasioDbContext`. Enums de negocio → `HasConversion<string>()`. Todas las fechas → `timestamp without time zone` (convención en `ConfigureConventions`). Índices únicos en `Usuario.Email`, `Matricula` y `RefreshToken.TokenHash`. |
| `Services/` | `AuthService`, `ReservaService`, `UsuarioService`, `ClaseService`, `MembresiaService`, `BonoService`. Los tres últimos devuelven DTOs de resumen, nunca la entidad EF. |
| `Controllers/` | `AuthController` (`[AllowAnonymous]`); el resto `[Authorize]`, con `[Authorize(Roles = nameof(Rol.Admin))]` por acción en las operaciones de gestión. |
| `Tasks/` | `AperturaCalendarioTask` (Coravel): crea las clases de la semana siguiente. Viernes 00:00. |
| `Dtos/` | Un archivo por entidad; DTOs de request con data annotations y DTOs de respuesta (`*ResumenDto`) separados de los de alta/edición. |
| `Migrations/` | `Initial`, `AgregarTablaUsuarios`, `RefactorPersistenciaYAuth`, `AgregarRolUsuario`, `AgregarRefreshTokens`. |
| `Gimnasio.Tests/Integration/` | `PostgresFixture` (Testcontainers) + `CrearReservaIntegrationTests`: la única cobertura real del `FOR UPDATE`. |

### Modelo de dominio

- **Usuario** 1—1 **Membresia**, 1—N **Reserva**, 1—N **Bono** (todas con FK y navegación).
- **Membresia**: `EsIlimitada`, `NombreMembresia`, créditos y fechas por periodo. Único campo de
  créditos que cuenta (`Usuario.CreditosDisponibles` se eliminó).
- **Bono**: paquete de sesiones con caducidad.
- **Clase**: `FechaHora`, `AforoMaximo`, N **Reserva**.
- **Reserva**: `EstadoReserva` y `TipoCreditoUsado` son **enums** persistidos como texto (`varchar(32)`).

### Roles y autorización

- `Usuario.Rol` (`Socio` por defecto, `Admin`). El **primer usuario registrado en una BD
  vacía se vuelve `Admin` automáticamente** (`AuthService.RegistrarAsync`, lee
  `_context.Usuarios.AnyAsync()` antes de insertar); el resto queda `Socio`. No hay
  invitación ni promoción vía API — para un segundo admin hay que tocar la BD a mano.
- El JWT lleva el rol en el claim estándar `ClaimTypes.Role`, así que
  `[Authorize(Roles = nameof(Rol.Admin))]` y `User.IsInRole(...)` funcionan sin configurar
  `RoleClaimType`.
- **Admin**: crear/editar/borrar `Clases`, `Membresias`, `Bonos`; listar/ver cualquier
  `Usuario`. **Socio**: solo sus propias reservas/perfil; `GET .../usuario/{usuarioId}`
  (membresías, bonos) exige `User.EsPropioOAdmin(usuarioId)` o devuelve 403.
- La migración `AgregarRolUsuario` hace *backfill*: al usuario de menor `Id` existente lo
  pone `Admin` (coherente con la regla de arranque), al resto `Socio`.

### Refresh tokens

- `POST /api/auth/registro` y `/login` devuelven `{ token, expiraEn, refreshToken }`.
  `POST /api/auth/refresh` (body `{ refreshToken }`) rota: revoca el token presentado y
  emite un access token + refresh token nuevos. `POST /api/auth/logout` revoca uno sin
  rotarlo.
- `RefreshToken` (tabla propia): `TokenHash` (SHA-256 del valor crudo, para poder buscar
  por igualdad — no PBKDF2, que lleva salt), `FechaExpiracion` (30 días,
  `Jwt:DiasExpiracionRefreshToken`), `FechaRevocacion` nullable.
- **Sin detección de reuso en cascada**: si alguien reutiliza un token ya rotado, esa
  llamada falla, pero no se revocan automáticamente el resto de sesiones del usuario
  (robo de refresh token). Ver "Pendiente real".
- Toda la lógica vive en `AuthService` (`RefrescarAsync`, `CerrarSesionAsync`,
  `GenerarRespuestaAsync` privado). `AuthService` ahora inyecta `IOptions<JwtSettings>`.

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

### 2026-10-14 — Autorización por rol (del apartado "Pendiente real")
- ~~Cualquier autenticado podía crear clases, membresías, bonos y listar usuarios~~ →
  enum `Rol` (`Socio`/`Admin`), claim en el JWT, `[Authorize(Roles=...)]` en las acciones
  de gestión y `EsPropioOAdmin()` en las rutas `/usuario/{usuarioId}`. Migración
  `AgregarRolUsuario` con backfill. 3 tests nuevos (`AuthServiceRolTests`) sobre el
  arranque de roles. Ver detalle arriba en "Roles y autorización".

### 2026-10-14 (misma sesión) — DTOs de respuesta, refresh tokens, tests de integración
- ~~CRUD devolvía entidades EF crudas~~ → `ClaseResumenDto`, `MembresiaResumenDto`,
  `BonoResumenDto`; el mapeo vive en el servicio, los controllers ya no proyectan nada.
- ~~Sin refresh tokens~~ → ver "Refresh tokens" arriba. Migración `AgregarRefreshTokens`.
  6 tests nuevos (`AuthServiceRefreshTokenTests`).
- ~~`CrearReservaAsync` sin cobertura de integración~~ → `Gimnasio.Tests/Integration/`
  con Testcontainers + Postgres real, 5 tests incluido uno de concurrencia (aforo 1, dos
  reservas en paralelo con conexiones distintas, verifica que el `FOR UPDATE` evita el
  sobrecupo). Requieren Docker; se descartó explícitamente la zona horaria en esta tanda
  (sin necesidad de negocio hoy).
- De paso, apareció y se resolvió un falso positivo de EF Core (`PendingModelChangesWarning`
  sin diff real con enums `HasConversion<string>()`) al aplicar `AgregarRefreshTokens`; ver
  nota en "Comandos".
- Total: **26 tests** (21 unitarios + 5 de integración).

## Pendiente real (no eran bugs)

- **Invitar/promover un segundo admin** sin editar la BD a mano.
- **Manejo de zona horaria** si el negocio deja de ser mono-sede (descartado explícitamente
  por ahora, sin necesidad de negocio).
- **Detección de reuso de refresh tokens robados**: hoy solo se rechaza la llamada que
  reutiliza un token ya rotado; no se revocan en cascada las demás sesiones del usuario.
- El `ALTER COLUMN` de `NombreMembresia` int→texto en `RefactorPersistenciaYAuth` no convierte
  datos preexistentes (asume BD vacía).
