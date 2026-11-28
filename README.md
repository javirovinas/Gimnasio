# API Gestión Gimnasio

API REST para gestionar reservas de clases, aforos, membresías, bonos, clientes y profesores
de un gimnasio. Incluye un cliente web en Angular (`Gimnasio.Web/`, ver más abajo).

## Stack

- **.NET 10** (ASP.NET Core Web API) — última LTS
- **PostgreSQL** con **EF Core 10** (Npgsql)
- **JWT** (HS256) para autenticación; hash de contraseñas con PBKDF2
- **Coravel** para tareas programadas
- **Swagger / OpenAPI** (solo en entorno Development)
- Tests con **xUnit** + EF Core InMemory (unitarios) y **Testcontainers** + Postgres real (integración)

## Puesta en marcha

### 1. Base de datos

Necesitas un PostgreSQL accesible. Por defecto se espera:

```
Host=localhost;Port=5432;Database=GymManagementDb;Username=gym_admin
```

### 2. Secretos (no se versionan)

La contraseña de la BD y la clave JWT se leen de *user secrets* en desarrollo
(`appsettings.json` solo tiene un marcador `CHANGE_ME`):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=GymManagementDb;Username=gym_admin;Password=TU_PASSWORD"

dotnet user-secrets set "Jwt:Key" "una-clave-aleatoria-de-al-menos-32-caracteres"
```

En producción, las mismas claves se pueden pasar como variables de entorno
(`ConnectionStrings__DefaultConnection`, `Jwt__Key`).

El CI comprueba con [gitleaks](https://github.com/gitleaks/gitleaks) que no haya secretos en
el historial (`.gitleaks.toml` y `.gitleaksignore` en la raíz). Para comprobarlo en local antes de
subir: `gitleaks git .`

### 3. Migraciones

```bash
dotnet ef database update --project Gimnasio.csproj
```

> Las migraciones asumen una base de datos vacía o sin datos incompatibles
> (por ejemplo, el cambio de `NombreMembresia` de entero a texto no convierte filas existentes).

### 4. Ejecutar

```bash
dotnet run --project Gimnasio.csproj
```

Swagger UI en la raíz: `https://localhost:7050/swagger` (o el puerto de `Properties/launchSettings.json`).

## Autenticación

1. `POST /api/auth/registro` — crea usuario y devuelve `{ token, expiraEn, refreshToken }`.
2. `POST /api/auth/login` — idem.
3. Enviar el access token en `Authorization: Bearer <token>` en el resto de llamadas.
4. Cuando expire (`expiraEn`, por defecto 60 min), `POST /api/auth/refresh` con
   `{ "refreshToken": "..." }` devuelve un access token y un refresh token **nuevos**; el
   refresh token usado queda revocado (rotación en cada uso).
5. `POST /api/auth/logout` con `{ "refreshToken": "..." }` revoca ese refresh token.

El refresh token dura 30 días (`Jwt:DiasExpiracionRefreshToken`), se guarda hasheado
(SHA-256) en la tabla `RefreshTokens` y nunca se devuelve en claro salvo en la respuesta
de alta/login/refresh. El resto de endpoints requieren el access token. El `UsuarioId`
se toma siempre del claim `sub`, nunca del cuerpo de la petición.

### Roles

Hay tres roles: `Socio`, `Profesor` y `Admin`. **El primer usuario que se registra en
una base de datos vacía se convierte en `Admin` automáticamente**; es el único
mecanismo de arranque, no hay invitaciones ni registro directo como `Profesor`. El
resto de registros quedan como `Socio`.

- **Admin** y **Profesor** (equivalentes salvo lo indicado): crear/editar/borrar
  clases, membresías y bonos; listar/ver/borrar cualquier usuario; ver y cancelar las
  reservas de cualquier socio; consultar la membresía/bonos de cualquiera.
- **Solo Admin**: cambiar el rol de un usuario (`PUT /api/usuarios/{id}/rol`) — es
  como se asciende a alguien a `Profesor` o `Admin`, o se le revoca el rol.
- **Borrado protegido**: no se puede borrar un perfil `Profesor` o `Admin` sin
  revocarle antes el rol a `Socio` (ni siquiera uno mismo), y no se puede quitar el
  rol al último `Admin` que quede.
- **Socio**: gestiona sus propias reservas y su propio perfil, y puede consultar su
  propia membresía/bonos (`/usuario/{usuarioId}` con su propio id; con el de otro
  usuario da 403 salvo que sea Admin/Profesor).

## Endpoints principales

| Método | Ruta | Descripción |
|--------|------|-------------|
| POST | `/api/auth/registro`, `/api/auth/login` | Alta / login (devuelven access + refresh token) |
| POST | `/api/auth/refresh`, `/api/auth/logout` | Renovar (rota el refresh token) / cerrar sesión |
| GET | `/api/clases/calendario?fechaInicio=&fechaFin=` | Clases del rango con aforo |
| GET | `/api/clases`, `/api/clases/{id}` | Listado / detalle (cualquier autenticado) |
| POST/PUT/DELETE | `/api/clases`, `/api/clases/{id}` | Crear/editar/borrar clase, con `duracionMinutos` y `profesorIds` (**Admin/Profesor**) |
| GET | `/api/reservas/mis-reservas` | Reservas del usuario |
| GET | `/api/reservas/usuario/{usuarioId}` | Reservas de cualquier usuario (**Admin/Profesor**) |
| POST | `/api/reservas` (`{ claseId }`) | Crear reserva |
| POST | `/api/reservas/{id}/cancelar` | Cancelar reserva propia, o cualquiera si eres **Admin/Profesor** |
| GET/PUT/DELETE | `/api/usuarios/me` | Perfil propio |
| GET | `/api/usuarios`, `/api/usuarios/{id}` | Listado (admite `?rol=`) / detalle (**Admin/Profesor**) |
| PUT | `/api/usuarios/{id}` | Editar nombre/teléfono de otro usuario (**Admin/Profesor**) |
| DELETE | `/api/usuarios/{id}` | Borrar perfil ajeno (**Admin/Profesor**, bloqueado si es Profesor/Admin) |
| PUT | `/api/usuarios/{id}/rol` | Cambiar el rol de alguien (**Admin**) |
| GET | `/api/membresias/usuario/{usuarioId}` | Propia o de otro si eres **Admin/Profesor** |
| POST/PUT/DELETE | `/api/membresias/...` | Alta/edición/borrado de membresía (**Admin/Profesor**) |
| GET | `/api/bonos/mis-bonos`, `/api/bonos/usuario/{usuarioId}` | Propios o de otro si eres **Admin/Profesor** |
| POST/PUT/DELETE | `/api/bonos/...` | Alta/edición/borrado de bono (**Admin/Profesor**) |

Las respuestas de los CRUD (`Clases`, `Membresias`, `Bonos`) son DTOs de resumen
(`ClaseResumenDto`, `MembresiaResumenDto`, `BonoResumenDto`), no las entidades de EF: no
exponen navegaciones ni el `PasswordHash`.

## Reglas de negocio

- **Reserva**: valida aforo (con bloqueo pesimista sobre la fila de la clase para evitar
  sobrecupo), reserva duplicada y clase no pasada. Resuelve el crédito en este orden:
  membresía ilimitada (máx. 1 clase/día) → créditos de membresía → bono.
- **Cancelación**: ≥8 h antes → crédito devuelto; entre 30 min y 8 h → crédito devuelto
  con aviso; <30 min → penalización, se pierde el crédito.
- **Apertura de calendario**: `AperturaCalendarioTask` (Coravel) crea las clases de la
  semana siguiente cada viernes a las 00:00, según un horario fijo por día. Cada clase hereda
  los profesores de la del mismo día y hora de la semana anterior; si no hay de quién copiar,
  se crea sin profesor (queda en el log y la web la marca para asignarlo a mano).
- **Membresía y bono en cola**: pueden coexistir, pero solo se gasta uno a la vez. Un bono
  comprado con una membresía vigente queda **en espera** hasta que la membresía se agote
  (créditos a 0 o fin del periodo; una ilimitada, solo al fin del periodo) y su caducidad se
  desplaza lo que haya esperado. Al revés, una membresía contratada con un bono vigente espera
  a que se agote el bono y su periodo arranca en ese momento, conservando la duración.
- **Renovación de membresía**: dar de alta una membresía a un socio que ya tiene una la
  sustituye si la actual está caducada; si aún está en su periodo, la nueva queda como
  **renovación** y empieza justo cuando acaba la actual (conserva la duración indicada; hasta
  entonces se gastan los créditos que queden). Solo puede haber una renovación pendiente.
  `GET /api/membresias/usuario/{id}` devuelve la actual con la renovación en `renovacion`.

## Cliente web (`Gimnasio.Web/`)

SPA en Angular. Vive en el mismo repo pero es un proyecto independiente (no está en
`Gimnasio.slnx`: Angular no es un proyecto MSBuild).

```bash
cd Gimnasio.Web
npm install   # solo la primera vez
npx ng serve  # http://localhost:4200
```

Para que funcione contra la API en `https://localhost:7050` necesitas, una vez:

1. **Confiar en el certificado de desarrollo**: `dotnet dev-certs https --trust`. En
   **Firefox** además hay que activar `security.enterprise_roots.enabled` en `about:config`
   y reiniciar el navegador (Firefox no usa el almacén de certificados de Windows).
2. **CORS**: ya configurado en `Program.cs` (política `ClienteWeb`) para el origen
   `http://localhost:4200`, definido en `Cors:AllowedOrigins` de
   `appsettings.Development.json`. Si cambias el puerto de `ng serve`, actualiza esa lista.

En `/calendario`, un **Admin o Profesor** ve un desplegable para mirar el calendario de
cualquier usuario registrado (de solo lectura: marca qué clases tiene reservadas, no se puede
reservar en su nombre); un **Socio** solo ve el suyo, no existe ese desplegable para él.

## Tests

```bash
dotnet test Gimnasio.Tests/Gimnasio.Tests.csproj
```

**Unitarios** (EF InMemory, rápidos): hash de contraseñas, arranque de roles (primer
usuario → Admin, resto → Socio), rotación/revocación de refresh tokens, y la
cancelación/devolución de crédito de `ReservaService`.

**Integración** (`Gimnasio.Tests/Integration/`, Testcontainers + Postgres real —
**requieren Docker**): `CrearReservaAsync` completo, incluido el `SELECT ... FOR UPDATE`
que EF InMemory no reproduce. Incluye un test de concurrencia (aforo 1, dos reservas en
paralelo con conexiones distintas) que verifica que el bloqueo pesimista evita el
sobrecupo. Tardan unos segundos más por el arranque del contenedor.

**E2E** (`Gimnasio.Tests/E2E/`, también **requieren Docker**): levantan la API completa en
memoria (`WebApplicationFactory`) contra un Postgres desechable y recorren por HTTP los flujos
reales: registro/login/refresh, permisos por rol, clases, reservas y cancelaciones, y la cola
membresía/bono. Para lanzar solo esta batería:

```bash
dotnet test Gimnasio.Tests/Gimnasio.Tests.csproj --filter "FullyQualifiedName~E2E"
```

## Estado / pendientes

Ver `CLAUDE.md` para el detalle. Resumen de lo que aún no está:

- Manejo de fechas con zona horaria (hoy todo es hora local / `timestamp without time zone`).
- Si un refresh token robado se reutiliza tras haber sido rotado, hoy solo se rechaza esa
  llamada; no se revocan en cascada el resto de sesiones del usuario.
- No se ha probado `Gimnasio.Web` en un navegador real desde una sesión de Claude Code (sin
  herramienta de automatización de navegador disponible); verificado por API con `curl` y
  con `ng build`.
- Crear cliente desde la web no genera contraseña aleatoria: el Admin/Profesor tiene que
  inventarse una y comunicarla a mano.
- Reservar o cancelar en nombre de otro usuario: el calendario por usuario (Admin/Profesor) es
  de solo lectura, no permite crear la reserva por esa persona.
