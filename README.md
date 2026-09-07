# API Gestión Gimnasio

API REST para gestionar reservas de clases, aforos, membresías y bonos de un gimnasio.

## Stack

- **.NET 10** (ASP.NET Core Web API) — última LTS
- **PostgreSQL** con **EF Core 10** (Npgsql)
- **JWT** (HS256) para autenticación; hash de contraseñas con PBKDF2
- **Coravel** para tareas programadas
- **Swagger / OpenAPI** (solo en entorno Development)
- Tests con **xUnit** + EF Core InMemory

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

1. `POST /api/auth/registro` — crea usuario y devuelve un JWT.
2. `POST /api/auth/login` — devuelve un JWT.
3. Enviar el token en `Authorization: Bearer <token>` en el resto de llamadas.

El resto de endpoints requieren token. El `UsuarioId` se toma siempre del claim `sub`
del token, nunca del cuerpo de la petición.

> No hay roles todavía: cualquier usuario autenticado puede llamar a los endpoints de
> gestión (crear clases, membresías, bonos, listar usuarios). Añadir autorización por
> rol es trabajo pendiente.

## Endpoints principales

| Método | Ruta | Descripción |
|--------|------|-------------|
| POST | `/api/auth/registro`, `/api/auth/login` | Alta / login |
| GET | `/api/clases/calendario?fechaInicio=&fechaFin=` | Clases del rango con aforo |
| GET/POST/PUT/DELETE | `/api/clases`, `/api/clases/{id}` | CRUD de clases |
| GET | `/api/reservas/mis-reservas` | Reservas del usuario |
| POST | `/api/reservas` (`{ claseId }`) | Crear reserva |
| POST | `/api/reservas/{id}/cancelar` | Cancelar reserva propia |
| GET/PUT/DELETE | `/api/usuarios/me` | Perfil propio |
| GET | `/api/usuarios`, `/api/usuarios/{id}` | Listado / detalle |
| GET/POST/PUT/DELETE | `/api/membresias/...` | CRUD de membresías |
| GET/POST/PUT/DELETE | `/api/bonos/...` | CRUD de bonos |

## Reglas de negocio

- **Reserva**: valida aforo (con bloqueo pesimista sobre la fila de la clase para evitar
  sobrecupo), reserva duplicada y clase no pasada. Resuelve el crédito en este orden:
  membresía ilimitada (máx. 1 clase/día) → créditos de membresía → bono.
- **Cancelación**: ≥8 h antes → crédito devuelto; entre 30 min y 8 h → crédito devuelto
  con aviso; <30 min → penalización, se pierde el crédito.
- **Apertura de calendario**: `AperturaCalendarioTask` (Coravel) crea las clases de la
  semana siguiente cada viernes a las 00:00, según un horario fijo por día.

## Tests

```bash
dotnet test Gimnasio.Tests/Gimnasio.Tests.csproj
```

Cubren el hash de contraseñas y la lógica de cancelación/devolución de crédito de
`ReservaService`. `CrearReservaAsync` usa `SELECT ... FOR UPDATE` y requiere PostgreSQL,
por lo que no está cubierto por tests unitarios.

## Estado / pendientes

Ver `CLAUDE.md` para el detalle. Resumen de lo que aún no está:

- Autorización por rol (admin vs. socio).
- Manejo de fechas con zona horaria (hoy todo es hora local / `timestamp without time zone`).
- Refresh tokens.
- Cobertura de integración de `CrearReservaAsync`.
