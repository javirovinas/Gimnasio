import { contextoApi, entrarPorUI, expect, registrar, test } from './apoyo';

test.describe('Autenticación', () => {
  test('registro de un socio nuevo desde la web', async ({ page }) => {
    const s = Math.random().toString(36).slice(2, 8);
    await page.goto('/registro');
    await page.getByLabel('Matrícula').fill(`web-${s}`);
    await page.getByLabel('Nombre').fill(`Socia Web ${s}`);
    await page.getByLabel('Teléfono (opcional)').fill('600111222');
    await page.getByLabel('Email').fill(`web-${s}@e2e.test`);
    await page.getByLabel('Contraseña (mín. 8 caracteres)').fill('clave1234');
    await page.getByRole('button', { name: 'Crear cuenta' }).click();

    await expect(page).toHaveURL(/\/calendario$/);
    await expect(page.getByRole('heading', { name: 'Calendario' })).toBeVisible();
    // Un socio no ve los enlaces de gestión.
    await expect(page.getByRole('link', { name: 'Mis reservas' })).toBeVisible();
    await expect(page.getByRole('link', { name: /Gestión/ })).toHaveCount(0);
  });

  test('registro con un email ya usado muestra un error', async ({ page }) => {
    const existente = await registrar(await contextoApi(), 'repetido');
    await page.goto('/registro');
    await page.getByLabel('Matrícula').fill(`otra-${Date.now()}`);
    await page.getByLabel('Nombre').fill('Repetido');
    await page.getByLabel('Email').fill(existente.email);
    await page.getByLabel('Contraseña (mín. 8 caracteres)').fill('clave1234');
    await page.getByRole('button', { name: 'Crear cuenta' }).click();

    await expect(page.locator('.error')).toBeVisible();
    await expect(page).toHaveURL(/\/registro$/);
  });

  test('login, cierre de sesión y login con contraseña incorrecta', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'login');

    await entrarPorUI(page, socio.email, socio.password);
    await page.getByRole('button', { name: 'Cerrar sesión' }).click();
    await expect(page).toHaveURL(/\/login$/);

    await page.getByLabel('Email').fill(socio.email);
    await page.getByLabel('Contraseña').fill('incorrecta');
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page.locator('.error')).toBeVisible();
    await expect(page).toHaveURL(/\/login$/);
  });

  test('sin sesión, las rutas protegidas llevan al login', async ({ page }) => {
    for (const ruta of ['/calendario', '/mis-reservas', '/perfil', '/gestion/clases']) {
      await page.goto(ruta);
      await expect(page).toHaveURL(/\/login$/);
    }
  });

  test('un socio no puede entrar en las pantallas de gestión', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'curioso');
    await entrarPorUI(page, socio.email, socio.password);

    for (const ruta of ['/gestion/clases', '/gestion/clientes', `/gestion/clientes/${socio.id}`]) {
      await page.goto(ruta);
      await expect(page).toHaveURL(/\/calendario$/);
    }
  });

  test('con el access token caducado, la web lo renueva sola con el refresh token', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'refresco');
    await entrarPorUI(page, socio.email, socio.password);

    // Sustituye el access token por uno inválido; el refresh token sigue siendo bueno.
    await page.evaluate(() => {
      for (const clave of Object.keys(localStorage)) {
        const valor = localStorage.getItem(clave) ?? '';
        if (valor.split('.').length === 3) localStorage.setItem(clave, `${valor.slice(0, -5)}xxxxx`);
      }
    });
    await page.goto('/perfil');

    await expect(page.getByText(socio.email)).toBeVisible();
    await expect(page).toHaveURL(/\/perfil$/);
  });
});
