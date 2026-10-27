import { Browser } from '@playwright/test';
import { ESTADO_ADMIN, Gestion, contextoApi, enDias, entrarPorUI, registrar, test } from './apoyo';

// Capturas de todas las pantallas (escritorio y móvil) en test-results/capturas, para
// revisión visual. No comprueban nada por sí mismas salvo que no haya errores de consola.
const TAMANOS = [
  { nombre: 'escritorio', viewport: { width: 1366, height: 900 } },
  { nombre: 'movil', viewport: { width: 390, height: 844 } },
];

async function capturar(browser: Browser, storageState: string | undefined, rutas: string[], prefijo: string) {
  for (const { nombre, viewport } of TAMANOS) {
    const contexto = await browser.newContext({ viewport, storageState, ignoreHTTPSErrors: true, locale: 'es-ES' });
    const page = await contexto.newPage();
    for (const ruta of rutas) {
      await page.goto(ruta);
      await page.waitForLoadState('networkidle');
      const archivo = ruta.replace(/^\//, '').replace(/\//g, '_') || 'inicio';
      await page.screenshot({ path: `test-results/capturas/${prefijo}-${archivo}-${nombre}.png`, fullPage: true });
    }
    await contexto.close();
  }
}

test('capturas de las pantallas', async ({ browser, page }) => {
  test.setTimeout(120_000);
  const gestion = await Gestion.crear();
  const socio = await registrar(await contextoApi(), 'capturas');
  await gestion.darMembresia(socio.id, 8);
  await gestion.darBono(socio.id, 5);
  for (const [dias, hora] of [[1, 9], [1, 18], [2, 10], [3, 19]]) await gestion.crearClase(enDias(dias, hora, 30));

  await capturar(browser, undefined, ['/login', '/registro'], 'anonimo');

  await entrarPorUI(page, socio.email, socio.password);
  const fichas = page.locator('.clase-ficha button', { hasText: 'Reservar' });
  if (await fichas.count()) await fichas.first().click();
  const estadoSocio = 'test-results/capturas/.socio.json';
  await page.context().storageState({ path: estadoSocio });
  await capturar(browser, estadoSocio, ['/calendario', '/mis-reservas', '/perfil'], 'socio');

  await capturar(browser, ESTADO_ADMIN, ['/gestion/clases', '/gestion/clientes', `/gestion/clientes/${socio.id}`], 'admin');
});
