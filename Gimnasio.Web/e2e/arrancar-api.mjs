// Arranca la API para las pruebas E2E de la web contra una base de datos propia
// (GimnasioWebE2E), que se recrea vacía en cada ejecución: así el primer usuario que se
// registra es Admin y nunca se toca la BD de desarrollo.
//
// Usa el contenedor de Postgres de desarrollo (por defecto gym_db_container; se puede
// cambiar con E2E_PG_CONTAINER). Crea, si no existe, el rol gym_e2e con contraseña fija:
// solo vive en ese Postgres local.
import { execFileSync, spawn } from 'node:child_process';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const contenedor = process.env.E2E_PG_CONTAINER ?? 'gym_db_container';
const baseDatos = 'GimnasioWebE2E';
const cadenaConexion = `Host=localhost;Port=5432;Database=${baseDatos};Username=gym_e2e;Password=gym_e2e`;
const proyectoApi = resolve(dirname(fileURLToPath(import.meta.url)), '../../Gimnasio.csproj');

function psql(sql) {
  // Dentro del contenedor, el usuario de POSTGRES_USER entra por socket local sin contraseña.
  execFileSync('docker', ['exec', contenedor, 'sh', '-c', `psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d postgres -c '${sql}'`], {
    stdio: 'inherit',
  });
}

psql(`DO $$ BEGIN IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = $r$gym_e2e$r$) THEN CREATE ROLE gym_e2e LOGIN PASSWORD $p$gym_e2e$p$; END IF; END $$;`);
psql(`DROP DATABASE IF EXISTS "${baseDatos}" WITH (FORCE);`);
psql(`CREATE DATABASE "${baseDatos}" OWNER gym_e2e;`);

execFileSync('dotnet', ['ef', 'database', 'update', '--project', proyectoApi, '--connection', cadenaConexion], {
  stdio: 'inherit',
});

const api = spawn('dotnet', ['run', '--project', proyectoApi, '--launch-profile', 'https', '--no-build'], {
  stdio: 'inherit',
  env: { ...process.env, ConnectionStrings__DefaultConnection: cadenaConexion },
});

for (const senal of ['SIGINT', 'SIGTERM']) process.on(senal, () => api.kill());
api.on('exit', (codigo) => process.exit(codigo ?? 0));
