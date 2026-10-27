import { defineConfig, devices } from '@playwright/test';

/**
 * Pruebas E2E de la web: Chromium sin ventana contra `ng serve` y la API real (que
 * e2e/arrancar-api.mjs levanta sobre una BD de pruebas vacía). Requiere Docker con el
 * contenedor de Postgres de desarrollo en marcha. Ver e2e/README.md.
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: 'http://localhost:4200',
    locale: 'es-ES',
    // El certificado de desarrollo de la API puede no estar instalado como de confianza.
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'preparacion', testMatch: /preparacion\.setup\.ts/ },
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
      dependencies: ['preparacion'],
    },
  ],
  webServer: [
    {
      // Compila antes para que `dotnet run --no-build` arranque rápido.
      command: 'dotnet build ../Gimnasio.csproj -v q && node e2e/arrancar-api.mjs',
      url: 'https://localhost:7050/swagger/index.html',
      ignoreHTTPSErrors: true,
      // Nunca reutilizar una API ya arrancada: estaría apuntando a la BD de desarrollo.
      reuseExistingServer: false,
      timeout: 240_000,
      stdout: 'ignore',
      stderr: 'pipe',
    },
    {
      command: 'npx ng serve --port 4200',
      url: 'http://localhost:4200',
      reuseExistingServer: true,
      timeout: 180_000,
    },
  ],
});
