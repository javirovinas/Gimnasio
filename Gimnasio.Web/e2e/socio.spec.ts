import { Gestion, contextoApi, enDias, entrarPorUI, expect, fichaClase, irASemanaDe, registrar, test, usuariosBase } from './apoyo';

test.describe('Socio', () => {
  let gestion: Gestion;
  test.beforeAll(async () => {
    gestion = await Gestion.crear();
  });

  test('ve la clase en el calendario, la reserva y la cancela desde "Mis reservas"', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'reserva');
    const fecha = enDias(2, 11, 5);
    await gestion.crearClase(fecha, 4);
    await gestion.darBono(socio.id, 3);

    await entrarPorUI(page, socio.email, socio.password);
    await irASemanaDe(page, fecha);
    const ficha = fichaClase(page, fecha);
    await expect(ficha).toContainText('0 / 4 plazas');
    await expect(ficha).toContainText(usuariosBase().profesor.nombre);

    await ficha.getByRole('button', { name: 'Reservar' }).click();
    await expect(page.locator('.aviso')).toContainText('Reserva creada');
    await expect(ficha).toContainText('1 / 4 plazas');

    await page.getByRole('link', { name: 'Mis reservas' }).click();
    const fila = page.locator('tbody tr').first();
    await expect(fila).toContainText('Bono');
    await expect(fila).toContainText('Activa');

    await fila.getByRole('button', { name: 'Cancelar' }).click();
    await expect(page.locator('.aviso')).toContainText('crédito devuelto');
    await expect(fila).toContainText('Cancelada_A_Tiempo');
    await expect(fila.getByRole('button', { name: 'Cancelar' })).toHaveCount(0);
  });

  test('sin créditos, reservar muestra el motivo y no ocupa plaza', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'sincredito');
    const fecha = enDias(2, 12, 10);
    await gestion.crearClase(fecha);

    await entrarPorUI(page, socio.email, socio.password);
    await irASemanaDe(page, fecha);
    const ficha = fichaClase(page, fecha);
    await ficha.getByRole('button', { name: 'Reservar' }).click();

    await expect(page.locator('.aviso')).toContainText('No tienes créditos');
    await expect(ficha).toContainText('0 / 5 plazas');
  });

  test('una clase llena muestra "Llena" y no deja reservar', async ({ page }) => {
    const api = await contextoApi();
    const primero = await registrar(api, 'primero');
    const socio = await registrar(api, 'tarde');
    const fecha = enDias(3, 13, 15);
    const clase = await gestion.crearClase(fecha, 1);
    await gestion.darBono(primero.id, 1);
    await api.post('https://localhost:7050/api/reservas', {
      data: { claseId: clase.id },
      headers: { Authorization: `Bearer ${primero.token}` },
    });

    await entrarPorUI(page, socio.email, socio.password);
    await irASemanaDe(page, fecha);
    const boton = fichaClase(page, fecha).getByRole('button');
    await expect(boton).toHaveText('Llena');
    await expect(boton).toBeDisabled();
  });

  test('navega entre semanas y vuelve a hoy', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'semanas');
    await entrarPorUI(page, socio.email, socio.password);

    const rango = page.locator('.calendario-controles__rango');
    const estaSemana = await rango.textContent();
    await page.getByRole('button', { name: 'Semana siguiente →' }).click();
    await expect(rango).not.toHaveText(estaSemana!);
    await page.getByRole('button', { name: '← Semana anterior' }).click();
    await page.getByRole('button', { name: '← Semana anterior' }).click();
    await page.getByRole('button', { name: 'Hoy' }).click();
    await expect(rango).toHaveText(estaSemana!);
    await expect(page.locator('.dia-calendario--hoy')).toHaveCount(1);
    await expect(page.locator('.dia-calendario')).toHaveCount(7);
  });

  test('ve y edita su perfil, con su membresía', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'perfil');
    await gestion.darMembresia(socio.id, 8);

    await entrarPorUI(page, socio.email, socio.password);
    await page.getByRole('link', { name: 'Perfil' }).click();
    const tarjeta = page.locator('.tarjeta-perfil');
    await expect(tarjeta).toContainText(socio.email);
    await expect(tarjeta).toContainText('Socio');
    await expect(tarjeta).toContainText('Fit');
    await expect(tarjeta).toContainText('Créditos disponibles: 8');

    await page.getByRole('button', { name: 'Editar datos' }).click();
    await page.getByLabel('Nombre').fill('Nombre Cambiado');
    await page.getByLabel('Teléfono').fill('699888777');
    await page.getByRole('button', { name: 'Guardar' }).click();

    await expect(tarjeta).toContainText('Nombre Cambiado');
    await expect(tarjeta).toContainText('699888777');
    await page.reload();
    await expect(tarjeta).toContainText('Nombre Cambiado');
  });
});
