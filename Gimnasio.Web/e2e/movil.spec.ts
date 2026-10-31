import { ESTADO_ADMIN, Gestion, contextoApi, enDias, entrarPorUI, expect, registrar, test } from './apoyo';

// En un móvil (390 px) ninguna pantalla debe ensanchar la página: la navegación pasa a varias
// líneas y las tablas se desplazan dentro de su marco.
test.use({ viewport: { width: 390, height: 844 } });

async function sinDesbordamiento(page: import('@playwright/test').Page, ruta: string) {
  await page.goto(ruta);
  await page.waitForLoadState('networkidle');
  const { ancho, visible } = await page.evaluate(() => ({
    ancho: document.documentElement.scrollWidth,
    visible: document.documentElement.clientWidth,
  }));
  expect(ancho, `ancho de ${ruta}`).toBeLessThanOrEqual(visible);
}

test('socio: sin desbordamiento horizontal', async ({ page }) => {
  const gestion = await Gestion.crear();
  const socio = await registrar(await contextoApi(), 'movil');
  await gestion.darBono(socio.id, 2);
  const clase = await gestion.crearClase(enDias(1, 20, 35));
  await (await contextoApi()).post('https://localhost:7050/api/reservas', {
    data: { claseId: clase.id },
    headers: { Authorization: `Bearer ${socio.token}` },
  });

  await entrarPorUI(page, socio.email, socio.password);
  for (const ruta of ['/calendario', '/mis-reservas', '/perfil']) await sinDesbordamiento(page, ruta);
});

test.describe('admin', () => {
  test.use({ storageState: ESTADO_ADMIN });

  test('admin: sin desbordamiento horizontal', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'movilficha');
    for (const ruta of ['/calendario', '/gestion/clases', '/gestion/clientes', `/gestion/clientes/${socio.id}`]) {
      await sinDesbordamiento(page, ruta);
    }
  });
});
