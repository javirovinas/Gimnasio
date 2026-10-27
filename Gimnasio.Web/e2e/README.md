# Pruebas E2E de la web (Playwright)

Recorren la web en un Chromium sin ventana contra la API real.

```bash
cd Gimnasio.Web
npx playwright install chromium   # solo la primera vez
npm run e2e                       # todas las pruebas
npx playwright show-report        # informe HTML (trazas y capturas de los fallos)
```

## Qué necesita

- **Docker** con el contenedor de Postgres de desarrollo en marcha (`gym_db_container`; otro
  nombre con la variable `E2E_PG_CONTAINER`).
- **User secrets de la API** configurados (la API arranca en Development y lee de ahí `Jwt:Key`).
- El puerto **7050** libre: si ya tienes la API arrancada, párala. Las pruebas nunca reutilizan
  una API en marcha, porque estaría apuntando a la BD de desarrollo.

## Cómo funciona

- `arrancar-api.mjs` recrea vacía la BD `GimnasioWebE2E` (con el rol `gym_e2e`) en ese
  contenedor, aplica las migraciones y arranca la API contra ella. **No toca la BD de
  desarrollo.**
- `preparacion.setup.ts` registra el Admin (primer usuario) y un Profesor y guarda sus
  sesiones en `e2e/.auth/` (ignorado por git).
- `apoyo.ts`: datos de prueba vía API (`Gestion`, `registrar`), login por la UI y una
  comprobación automática que hace fallar cualquier prueba con errores en la consola del navegador.
- `capturas.spec.ts` guarda capturas de todas las pantallas (escritorio y móvil) en
  `test-results/capturas/` para revisarlas a ojo.
