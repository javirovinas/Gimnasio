# CLAUDE.md

Guía para trabajar en este repositorio. Está en español porque el dominio y el código lo están.

## Qué es

API REST en **ASP.NET Core (net10.0)** para gestionar un gimnasio: reservas de clases, aforos,
membresías, bonos, clientes y profesores. Persistencia en **PostgreSQL** con **EF Core (Npgsql)**.
Autenticación **JWT** con refresh tokens rotativos (hash de contraseñas PBKDF2). Tareas
programadas con **Coravel**. **Swagger** solo en Development. Tests con **xUnit**: unitarios con
EF Core InMemory y de integración con **Testcontainers** (Postgres real) en `Gimnasio.Tests/`.
Cliente web en **Angular** (`Gimnasio.Web/`, ver sección propia más abajo).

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

**Escaneo de secretos (gitleaks):** el job `secretos` del CI pasa `gitleaks git .` por todo el
historial. `.gitleaks.toml` añade a las reglas de serie `connection-string-password` (las de serie
no detectan la clave Password de las cadenas de conexión; `CHANGE_ME` está permitido). `.gitleaksignore`
lista los falsos positivos revisados (claves JWT de tests, rol `gym_e2e`, `TU_PASSWORD` del README)
por huella `commit:archivo:regla:línea`. En local: `gitleaks git .` (debe decir *no leaks found*).
Si aparece un falso positivo nuevo, revisarlo y añadir su huella; un secreto real se quita del
historial con `git filter-repo --replace-text` (se hizo el 2026-11-28 con la contraseña de la BD).

**Nota:** hay datos de prueba en la BD de desarrollo (`ana@test.com` / `clave1234`, ahora **Admin**
por ser el primer usuario registrado; una clase de dic. 2026; una membresía). Bórralos o recrea la
BD si molestan.

## Arquitectura

Flujo por capas: **Controller → Service (interfaz en `Interfaces/`) → `GimnasioDbContext`**.
Los servicios se registran en `Program.cs` con `AddScoped` (`IJwtTokenService` es singleton).

| Carpeta | Contenido |
|---|---|
| `Models/` | Entidades EF (`BaseEntity` da el `Id`). `Usuario` tiene `PasswordHash` con `[JsonIgnore]`, `Rol` y la colección `RefreshTokens`. |
| `Enums/` | `EstadoReserva`, `TipoCreditoUsado` (incluye `Ninguno`), `NombreMembresia` (con `[Description]`), `Rol` (`Socio`/`Profesor`/`Admin`) + `RolesGestion.AdminOProfesor`. |
| `Auth/` | `PasswordHasher` (PBKDF2), `JwtTokenService` (mete el claim `ClaimTypes.Role`), `JwtSettings`, `RefreshTokenGenerator` (token crudo + hash SHA-256). |
| `Extensions/` | `EnumExtensions.GetDescription()` (solo para mostrar); `ClaimsPrincipalExtensions.GetUsuarioId()` lee el claim `sub`; `.EsPropioOGestor(usuarioId)` para rutas `/usuario/{usuarioId}` (Admin, Profesor o el propio dueño). |
| `DbContext/` | `GimnasioDbContext`. Enums de negocio → `HasConversion<string>()`. Todas las fechas → `timestamp without time zone` (convención en `ConfigureConventions`). Índices únicos en `Usuario.Email`, `Matricula` y `RefreshToken.TokenHash`. Many-to-many `Clase.Profesores`↔`Usuario.ClasesComoProfesor` vía tabla `ClaseProfesor`. |
| `Services/` | `AuthService`, `ReservaService`, `UsuarioService`, `ClaseService`, `MembresiaService`, `BonoService`. Los cuatro últimos devuelven DTOs de resumen, nunca la entidad EF. `ColaCreditos` (clase estática, no se registra en DI): cola membresía/bono, ver "Membresía y bono en cola". |
| `Controllers/` | `AuthController` (`[AllowAnonymous]`); el resto `[Authorize]`, con `[Authorize(Roles = RolesGestion.AdminOProfesor)]` en las operaciones de gestión y `[Authorize(Roles = nameof(Rol.Admin))]` solo en `PUT /api/usuarios/{id}/rol`. |
| `Tasks/` | `AperturaCalendarioTask` (Coravel): crea las clases de la semana siguiente. Viernes 00:00. Cada clase copia los profesores (los que sigan siendo `Profesor`) de la del mismo día y hora de la semana anterior; si no hay, la crea **sin profesor** y deja un `LogWarning`. `AbrirSemanaSiguienteAsync(hoy)` es el punto de entrada testeable. |
| `Dtos/` | Un archivo por entidad; DTOs de request con data annotations y DTOs de respuesta (`*ResumenDto`) separados de los de alta/edición. |
| `Migrations/` | `Initial`, `AgregarTablaUsuarios`, `RefactorPersistenciaYAuth`, `AgregarRolUsuario`, `AgregarRefreshTokens`, `AgregarProfesoresYDuracionClase`, `MembresiaYBonoEnEspera`. |
| `Gimnasio.Tests/Integration/` | `PostgresFixture` (Testcontainers) + `CrearReservaIntegrationTests`: la única cobertura real del `FOR UPDATE`. |
| `Gimnasio.Tests/E2E/` | Batería E2E por HTTP: `ApiFixture` levanta la API real (`WebApplicationFactory<Program>`, entorno `Testing`, sin user secrets) contra un Postgres de Testcontainers, registra Admin (primer usuario) y Profesor, y ofrece atajos (`RegistrarAsync`, `CrearClaseAsync`, `DarBonoAsync`, `DarMembresiaAsync`). Todas las clases comparten la colección `ColeccionApi` (un contenedor). Por eso `Program.cs` termina con `public partial class Program { }`. |
| `Gimnasio.Web/` | SPA Angular (standalone, sin NgModules). No está en `Gimnasio.slnx` (Angular no es proyecto MSBuild); vive como carpeta hermana en el mismo repo. Ver sección "Frontend" más abajo. |

### Modelo de dominio

- **Usuario** 1—1 **Membresia**, 1—N **Reserva**, 1—N **Bono** (todas con FK y navegación).
- **Membresia**: `EsIlimitada`, `NombreMembresia`, créditos y fechas por periodo. Único campo de
  créditos que cuenta (`Usuario.CreditosDisponibles` se eliminó).
- **Bono**: paquete de sesiones con caducidad. `FechaAlta` y `EnEspera` para la cola con la membresía.
- **Membresia.EnEspera** / **Bono.EnEspera**: ver "Membresía y bono en cola".
- **Clase**: `FechaHora`, `DuracionMinutos` (60 por defecto), `AforoMaximo`, N **Reserva**,
  N—N **Usuario** (`Profesores`, tabla puente `ClaseProfesor`; sin restricción de rol a nivel de
  BD, se valida en `ClaseService` que cada id exista y tenga `Rol.Profesor`). La regla de "al
  menos un profesor" solo se aplica al crear/editar por la API: `AperturaCalendarioTask` puede
  dejar clases sin profesor (la web las marca "Sin profesor" para que el staff las complete).
- **Reserva**: `EstadoReserva` y `TipoCreditoUsado` son **enums** persistidos como texto (`varchar(32)`).

### Roles y autorización

- `Usuario.Rol`: `Socio` (por defecto), `Profesor`, `Admin`. El **primer usuario registrado en
  una BD vacía se vuelve `Admin` automáticamente** (`AuthService.RegistrarAsync`, lee
  `_context.Usuarios.AnyAsync()` antes de insertar); el resto queda `Socio`. No hay registro
  directo como Profesor: se promociona a alguien ya registrado vía `PUT /api/usuarios/{id}/rol`.
- El JWT lleva el rol en el claim estándar `ClaimTypes.Role`, así que `[Authorize(Roles=...)]`
  y `User.IsInRole(...)` funcionan sin configurar `RoleClaimType`. `Enums.RolesGestion.AdminOProfesor`
  = `"Admin,Profesor"` (coma = OR lógico en `[Authorize(Roles=...)]`), para no repetir la
  combinación por todos los controllers.
- **Admin y Profesor** (equivalentes salvo lo indicado): crear/editar/borrar `Clases`,
  `Membresias`, `Bonos`; listar/ver/borrar cualquier `Usuario`; ver y cancelar las reservas de
  cualquier socio (`GET /api/reservas/usuario/{usuarioId}`, `CancelarReservaAsync(..., esGestor:
  true)` que se salta la comprobación de propiedad). `GET .../usuario/{usuarioId}` (membresías,
  bonos) exige `User.EsPropioOGestor(usuarioId)` (Admin, Profesor o el propio dueño) o 403.
- **Solo Admin**: cambiar el rol de cualquier usuario (`PUT /api/usuarios/{id}/rol`). Ascender o
  revocar Profesor/Admin es una acción más sensible que "gestionar clientes" y no se delega.
- **Borrado de perfiles protegido**: ni Admin ni Profesor pueden borrar un perfil cuyo `Rol` sea
  `Profesor` o `Admin` — hay que revocarle el rol a `Socio` primero (`UsuarioService.EliminarAsync`).
  Esta misma regla protege también el autoborrado (`DELETE /api/usuarios/me`).
  `CambiarRolAsync` además bloquea quitarle el rol **al último Admin** (`"No puedes quitar el
  rol al último administrador"`), para no dejar la aplicación sin ningún admin.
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

### Membresía y bono en cola (`Services/ColaCreditos.cs`)

Pueden coexistir, pero **solo se gasta uno a la vez**: lo contratado mientras lo otro sigue
vigente queda `EnEspera = true` y no se usa para reservar.
- **Bono comprado con membresía vigente** (o con una membresía en espera) → en espera. Arranca
  cuando la membresía se agota: créditos a 0, o fin del periodo. Una **ilimitada solo se agota
  al terminar el periodo** (mientras dure, el bono no se toca, ni siquiera para una 2ª clase el
  mismo día). Al arrancar, su `FechaCaducidad` se desplaza lo que haya durado la espera
  (`momento − FechaAlta`), es decir, conserva la validez que tenía al venderse.
- **Membresía contratada con un bono vigente** → en espera, con fechas provisionales. Arranca
  cuando el bono se agota (sesiones a 0 o caducado): `FechaInicioPeriodo = max(momento, inicio
  provisional)` y `FechaFinPeriodo` conserva la duración.
- "Momento de agotamiento": si fue por fecha, esa fecha (fin de periodo / caducidad); si fue
  por gastar créditos/sesiones, ahora.
- **Activación perezosa, sin tarea programada**: `ColaCreditos.ActivarEnEsperaAsync` se llama al
  reservar (antes de elegir crédito y después de gastarlo, para capturar el momento exacto),
  al consultar membresía/bonos (`GET` → puede escribir) y al editar/borrar membresía o bono.
  No guarda; el llamador hace `SaveChangesAsync`. Encadena (bono → membresía → bono comprado
  durante la espera) con un bucle acotado.
- Devolver crédito al cancelar ignora lo que está en espera; con varios bonos activos se usa (y
  se devuelve a) el de caducidad más próxima.
- Si se devuelve un crédito de membresía tras haber arrancado ya el bono, ambos quedan activos y
  se gasta primero la membresía (orden de `CrearReservaAsync`).

### Renovación de membresía (2026-10-31)

Decisión del usuario: renovar = **crear una membresía nueva** (el socio ha pagado y elige tipo)
sobre la anterior. Usuario–Membresía pasa de 1:1 a **1:N** (migración `MembresiasConRenovacion`:
el índice de `UsuarioId` deja de ser único), pero en la práctica hay como mucho dos filas:
- **Actual** = `ColaCreditos.MembresiaActual`: la primera (por inicio) cuyo periodo no ha
  terminado o que está en espera; si todas terminaron, la última.
- **Renovación** = `ColaCreditos.Renovacion`: la posterior a la actual.
- `CrearAsync`: actual caducada (fin < ahora) → se borra y la nueva la sustituye. Actual aún en
  su periodo → la nueva es renovación: `inicio = max(dto.inicio, actual.fin)`, conserva la
  duración, sin `EnEspera`. Decisión: **empieza al acabar el periodo**, aunque la actual se haya
  quedado antes sin créditos. Rechaza si ya hay renovación o si la actual está en espera de un bono.
- `ActivarEnEsperaAsync` borra las membresías anteriores a la actual (la vieja desaparece en
  cuanto empieza la renovación); como lo llama `CrearReservaAsync`, se gasta ya la renovación.
- Editar el fin de la actual arrastra el inicio de la renovación; la renovación no puede empezar
  antes de que acabe la actual. Borrar la actual con renovación pendiente la hace empezar ya.
- Perfil: `TipoRenovacion`/`InicioRenovacion`. Web: botón "Renovar membresía" (propone mismo
  tipo/créditos, un mes desde que acabe la actual), tarjeta de la renovación y etiqueta "Caducada".
- Caso límite sin resolver: si la actual se queda sin créditos, el socio gasta un bono, y luego
  empieza la renovación, membresía y bono quedan activos a la vez (se gasta primero la membresía;
  el bono no desplaza su caducidad).

### Reglas de negocio (en `ReservaService`)

- **Crear reserva**: transacción + `SELECT ... FOR UPDATE` sobre la clase → valida clase no pasada →
  aforo → sin duplicada → resuelve crédito: ilimitada (máx. 1 clase/día) › créditos de membresía › bono.
- **Cancelar reserva**: solo la propia (`userId` del token). ≥8 h → `Cancelada_A_Tiempo` + crédito;
  30 min–8 h → `Cancelada_Tarde` + crédito; <30 min → `Penalizada`, pierde el crédito.

## Frontend (`Gimnasio.Web/`)

SPA Angular (standalone components, sin NgModules), creada con `ng new` (Angular 22). No está en
`Gimnasio.slnx`; se arranca aparte.

```bash
cd Gimnasio.Web
npx ng serve            # http://localhost:4200
npx ng build             # comprobar que compila sin tocar el navegador
```

- `environments/environment.ts` → `apiUrl: 'https://localhost:7050/api'`. Para que el navegador
  acepte la llamada: **certificado de desarrollo confiado** (`dotnet dev-certs https --trust`;
  en Firefox, además, activar `security.enterprise_roots.enabled` en `about:config`, porque
  Firefox no usa el almacén de certificados de Windows) y **CORS en la API** (`Program.cs`,
  política `ClienteWeb`, orígenes en `Cors:AllowedOrigins` de `appsettings.Development.json`).
- `core/services/auth.service.ts`: guarda `token`/`refreshToken` en `localStorage`, decodifica
  el claim de rol del JWT para los guards (sin verificar firma — el navegador ya confía en lo
  que él mismo guardó al hacer login). `core/interceptors/auth.interceptor.ts`: añade
  `Authorization: Bearer`, y en un 401 refresca una vez y repite la petición; si el refresco
  también falla, limpia sesión y manda a `/login`.
- `core/utils/fecha.util.ts` → `fechaLocalIso()`: **nunca usar `Date.toISOString()`** para mandar
  fechas a la API. La API no gestiona zonas horarias (todo es `timestamp without time zone`);
  `toISOString()` convierte a UTC y desplaza la hora según el huso del navegador, lo que además
  provoca un 500 (`Cannot write DateTime with Kind=Utc...`) si Npgsql detecta el Kind. Siempre
  mandar hora de pared local con `fechaLocalIso()`.
- Rutas protegidas: `authGuard` (autenticado) y `gestorGuard` (Admin o Profesor) en
  `core/guards/auth.guard.ts`. `/gestion/clases`, `/gestion/clientes` y `/gestion/clientes/:id`
  usan `gestorGuard`; dentro de la página de cliente, los botones de cambio de rol solo se
  muestran si `authService.rol() === 'Admin'`.
- Páginas (`features/`): `auth/login`, `auth/registro`, `calendario` (ver clases + reservar),
  `mis-reservas` (cancelar propias), `perfil` (ver/editar propio), `admin/clases` (CRUD de
  clases con duración y profesores), `admin/clientes` (listado + alta de cliente) y
  `admin/cliente-detalle` (perfil propio editable, membresía con crear/editar/borrar, bonos,
  reservas, borrar perfil y cambiar rol — pensada para Admin/Profesor).
- **Pruebas E2E con Playwright** (`Gimnasio.Web/e2e/`, `npm run e2e`; detalle en
  `e2e/README.md`): Chromium sin ventana contra `ng serve` y la API real. `arrancar-api.mjs`
  recrea vacía la BD `GimnasioWebE2E` (rol `gym_e2e`) en el contenedor `gym_db_container` y
  arranca la API contra ella — nunca la BD de desarrollo; requiere Docker y el puerto 7050
  libre. Cualquier error de consola del navegador hace fallar la prueba (fixture automático en
  `apoyo.ts`). `capturas.spec.ts` deja capturas de escritorio y móvil en `test-results/capturas/`.
  Ojo con los formularios de edición: Angular los rellena de forma asíncrona, hay que esperar
  el valor (`toHaveValue`) antes de escribir.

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
21. ~~Sin CI~~ → `.github/workflows/ci.yml` (build + test en push/PR a `master`, y job
    `secretos` con gitleaks).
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

### 2026-10-14 (misma sesión) — Rol Profesor, clases con profesores/duración, gestión de clientes
Petición directa del usuario (no backlog), ver detalle en "Roles y autorización" y "Modelo de
dominio" arriba:
- Nuevo rol `Profesor`. Equivalente a `Admin` para gestionar `Clases`, `Membresias`, `Bonos`,
  `Usuarios` (listar/ver/borrar) y `Reservas` (ver/cancelar cualquiera). Solo `Admin` puede
  cambiar roles (`PUT /api/usuarios/{id}/rol`).
- `Clase` ahora tiene `DuracionMinutos` (60 por defecto) y una lista de `Profesores`
  (N—N con `Usuario`, validados como `Rol.Profesor` al crear/editar la clase; falla si la lista
  está vacía, si algún id no existe o si alguno no es Profesor).
- Borrado de perfiles protegido: no se puede borrar un `Profesor` ni un `Admin` sin revocarle
  antes el rol a `Socio` (misma regla para quien sea que intente borrar, y también para el
  autoborrado). No se puede quitar el rol al último `Admin`.
- Migración `AgregarProfesoresYDuracionClase` (columna + tabla puente `ClaseProfesor`).
  12 tests nuevos (`ClaseServiceTests`, `UsuarioServiceTests`, un caso de `esGestor` en
  `ReservaServiceCancelacionTests`). Total: **38 tests**.
- Frontend: `Gimnasio.Web` ganó `/gestion/clases` (crear/editar/borrar con duración y selector
  múltiple de profesores) y `/gestion/clientes` + `/gestion/clientes/:id` (listar, ver perfil,
  membresía, bonos y reservas de un cliente, borrar, y cambiar rol si eres Admin). Guard
  `gestorGuard` (Admin o Profesor) sustituye a `adminGuard` en esas rutas.

### 2026-10-14 (misma sesión) — Editar membresía y crear/editar clientes desde la web
- `Gimnasio.Web`: la tarjeta de membresía en `/gestion/clientes/:id` tiene ahora un botón
  "Editar" (reutiliza el formulario de creación, precargado; llama a `PUT /api/membresias/{id}`
  en vez de `POST`), con un campo adicional para ajustar `creditosDisponibles` por separado de
  `creditosTotalesPeriodo`.
- **Crear cliente desde "Clientes"**: nuevo botón que da de alta un socio (matrícula, nombre,
  teléfono, email, contraseña) reutilizando `POST /api/auth/registro` (sigue `[AllowAnonymous]`,
  no hace falta endpoint nuevo). **Importante**: `UsuariosService.crearCliente()` descarta el
  `{ token, refreshToken }` que devuelve esa llamada — si se guardara en `localStorage` se
  pisaría la sesión del Admin/Profesor que está creando el cliente.
- **Editar perfil de otro usuario**: nuevo `PUT /api/usuarios/{id}` (Admin/Profesor) que reutiliza
  `UsuarioService.ActualizarPerfilAsync` (ya aceptaba cualquier `usuarioId`, solo faltaba una
  ruta no restringida a "me"). Mismo alcance que la autoedición: `nombre`/`telefono`; matrícula
  y email no son editables desde aquí.
- Verificado que la invariante "siempre hay al menos un Admin" (bloqueo en `CambiarRolAsync`)
  sigue intacta: ninguno de estos cambios toca `Rol` ni borra usuarios.

### 2026-10-14 (misma sesión) — Membresía/bono excluyentes, calendario por usuario para staff
- *(Sustituido el 2026-10-27 por "Membresía y bono en cola", ver más abajo.)*
  **Membresía y bono excluyentes hacia delante**: `BonoService.CrearAsync` rechazaba dar de alta
  un bono si el usuario tiene una membresía **activa** (`FechaInicioPeriodo <= now <=
  FechaFinPeriodo`). La dirección contraria sigue permitida a propósito: crear una membresía NO
  comprueba si hay un bono con sesiones pendientes (es el caso normal de alguien que pasa de
  bonos a membresía y le quedan sesiones sueltas por gastar). 3 tests nuevos (`BonoServiceTests`).
  Total: **41 tests**.
- **Calendario por usuario (solo Admin/Profesor)**: en `/calendario`, si el rol es Admin o
  Profesor aparece un desplegable para mirar el calendario de cualquier usuario registrado
  (reutiliza `GET /api/reservas/usuario/{usuarioId}`, cruzando por `claseId`); en ese modo la
  acción es de solo lectura ("Reservada" / nada), no se puede reservar en nombre de otro
  (ver "Pendiente real"). Para un Socio no existe el desplegable: solo ve el suyo (el backend
  ya lo impedía — `GET /api/usuarios` y `GET /api/reservas/usuario/{id}` son
  `[Authorize(Roles = RolesGestion.AdminOProfesor)]` —, esto es solo la parte de UI).

### 2026-10-14 (misma sesión) — Vista de calendario en cuadrícula semanal
- `/calendario` ya no es una tabla plana de los próximos 14 días: es una cuadrícula de 7
  columnas (lunes a domingo) con navegación `← Semana anterior` / `Hoy` / `Semana siguiente →`.
  `Calendario` (componente) mantiene `inicioSemana` (el lunes mostrado) y agrupa las clases
  devueltas por `GET /api/clases/calendario` en un array de 7 días; cada celda lista sus
  "fichas" de clase (hora, duración, profesores, plazas y la acción de reservar o la etiqueta
  "Reservada" si se está mirando el calendario de otro usuario). Responsive: pasa a una sola
  columna por debajo de 860px. Sin cambios de API — es puramente de presentación.

### 2026-10-27 — Membresía y bono en cola (sustituye a "excluyentes")
- Ya no se bloquea crear un bono con membresía activa: queda **en espera** y arranca al agotarse
  la membresía; y al revés, una membresía contratada con un bono vigente espera al bono. Detalle
  en "Membresía y bono en cola" arriba. Decisiones del usuario: arranque automático del periodo
  de la membresía; con ilimitada el bono espera al fin del periodo; la caducidad del bono se
  recalcula al arrancar.
- Migración `MembresiaYBonoEnEspera` (`Membresias.EnEspera`, `Bonos.EnEspera`, `Bonos.FechaAlta`
  con backfill a `LOCALTIMESTAMP`). `EnEspera` en `MembresiaResumenDto` / `BonoResumenDto`.
- Web: `/gestion/clientes/:id` muestra "En espera" en membresía y bonos y recarga la otra parte
  tras editar/borrar (puede haber arrancado algo).
- Tests: `ColaCreditosTests` (8), `BonoServiceTests` adaptado, 1 de integración nuevo
  (membresía con 1 crédito + bono en espera → 1ª reserva con membresía, 2ª con bono).
  Total: **50 tests** (44 unitarios + 6 de integración).

### 2026-10-27 — Batería E2E por HTTP
- `Gimnasio.Tests/E2E/` (35 tests): auth (registro, login, refresh con rotación, logout, 401),
  usuarios y roles (403 de socio en gestión, protecciones de borrado y último admin), clases
  (CRUD, validación de profesores/aforo, calendario), reservas (bono, membresía, duplicada, sin
  crédito, aforo lleno, ilimitada 1/día, las tres políticas de cancelación, cancelación ajena y
  por gestor) y la cola membresía/bono. Se verificó que detecta regresiones mutando el umbral de
  cancelación (8 h → 1 h): falla el caso de 2 h.
- Paquete nuevo en tests: `Microsoft.AspNetCore.Mvc.Testing`. Fechas enviadas como hora de
  pared sin zona (`ApiFixture.Fecha`), igual que el cliente web.
- Total: **85 tests** (44 unitarios + 6 de integración + 35 E2E). Integración y E2E requieren Docker.

### 2026-10-27 — Profesores en las clases de la apertura automática
- `AperturaCalendarioTask` creaba clases sin profesor pese a la regla de "al menos uno". Ahora
  copia los profesores del mismo hueco de la semana anterior (solo los que sigan con rol
  `Profesor`); sin datos, crea la clase sin profesor y avisa en el log (decisión del usuario).
- Web: `/gestion/clases` marca esas clases con la etiqueta "Sin profesor".
- 4 tests nuevos (`AperturaCalendarioTaskTests`). Total: **89 tests**.

### 2026-10-27 — Prueba de la web en navegador (Playwright)
- 22 recorridos E2E (auth, socio, gestión como Profesor y Admin, móvil, capturas), todos en verde.
- Problemas encontrados en la revisión visual (con pruebas E2E que los cubren tras el arreglo):
  1. ~~El socio no veía en su calendario qué clases tenía reservadas.~~ **Arreglado 2026-10-31**:
     el calendario carga siempre las reservas activas del usuario mirado (`mis-reservas` o
     `usuario/{id}`) junto con las clases; en el propio muestra "Reservada" + botón "Cancelar".
  2. ~~Móvil: desbordamiento horizontal.~~ **Arreglado**: la nav hace wrap y, por debajo de
     640 px, `.tabla` se desplaza dentro de su marco (`movil.spec.ts` comprueba scrollWidth).
  3. ~~Enums crudos en la UI.~~ **Arreglado**: textos en `core/utils/etiquetas.ts`
     (`ETIQUETA_MEMBRESIA`, `ETIQUETA_ESTADO_RESERVA`, `ETIQUETA_CREDITO_USADO`).
  4. ~~El perfil no mostraba bonos.~~ **Arreglado**: lista de bonos (vía `bonos/mis-bonos`) con
     "En espera"; "Créditos disponibles" solo se muestra si hay membresía.
  5. ~~Los "Eliminar" no pedían confirmación.~~ **Arreglado**: `confirm()` nativo con el detalle
     de lo que se borra (clases, clientes, membresía, bono). En Playwright los diálogos se
     descartan solos: usar `conConfirmacion()` de `apoyo.ts` (registra el manejador antes del click).
  6. ~~Espaciado en la ficha de cliente.~~ **Arreglado** en `cliente-detalle.scss`; el estado de
     las reservas usa la misma etiqueta de color que "Mis reservas" (`claseEstadoReserva`).

## Pendiente real (no eran bugs)

- **Manejo de zona horaria** si el negocio deja de ser mono-sede (descartado explícitamente
  por ahora, sin necesidad de negocio).
- **Detección de reuso de refresh tokens robados**: hoy solo se rechaza la llamada que
  reutiliza un token ya rotado; no se revocan en cascada las demás sesiones del usuario.
- El `ALTER COLUMN` de `NombreMembresia` int→texto en `RefactorPersistenciaYAuth` no convierte
  datos preexistentes (asume BD vacía).
- Crear cliente desde la web no permite fijar matrícula duplicada ni generar contraseña
  aleatoria: el Admin/Profesor tiene que inventarse y comunicar la contraseña a mano.
- **Reservar/cancelar en nombre de otro usuario**: en el calendario por usuario (Admin/Profesor),
  hoy es de solo lectura — marca qué clases tiene reservadas esa persona pero no deja crear la
  reserva por ella. Haría falta un endpoint nuevo (`CrearReservaAsync` toma el `userId` de quien
  reserva, no de un tercero) y decidir si pasa por las mismas reglas de crédito que el autoservicio.
