import {
  ESTADO_ADMIN,
  ESTADO_PROFESOR,
  Gestion,
  conConfirmacion,
  contextoApi,
  enDias,
  entrarPorUI,
  expect,
  fichaClase,
  irASemanaDe,
  registrar,
  test,
  usuariosBase,
} from './apoyo';

test.describe('Gestión como Profesor', () => {
  test.use({ storageState: ESTADO_PROFESOR });

  test('crea, edita y elimina una clase desde "Gestión · Clases"', async ({ page }) => {
    const { profesor } = usuariosBase();
    const fecha = enDias(6, 17, 45);
    const iso = `${fecha.getFullYear()}-${String(fecha.getMonth() + 1).padStart(2, '0')}-${String(fecha.getDate()).padStart(2, '0')}`;

    await page.goto('/gestion/clases');
    await page.getByLabel('Fecha').fill(iso);
    await page.getByLabel('Hora').fill('17:45');
    await page.getByLabel('Duración (min)').fill('50');
    await page.getByLabel('Aforo máximo').fill('6');
    await page.getByLabel('Profesores').selectOption({ label: profesor.nombre });
    await page.getByRole('button', { name: 'Crear clase' }).click();

    await expect(page.locator('.aviso')).toContainText('Clase creada');
    const fila = page.locator('tbody tr').filter({ hasText: '17:45' }).filter({ hasText: '50 min' });
    await expect(fila).toHaveCount(1);
    await expect(fila).toContainText(profesor.nombre);
    await expect(fila).toContainText('0 / 6');

    await fila.getByRole('button', { name: 'Editar' }).click();
    // Angular rellena el formulario de edición de forma asíncrona: esperar antes de escribir.
    await expect(page.getByLabel('Aforo máximo')).toHaveValue('6');
    await page.getByLabel('Aforo máximo').fill('9');
    await page.getByRole('button', { name: 'Guardar cambios' }).click();
    await expect(page.locator('.aviso')).toContainText('Clase actualizada');
    await expect(fila).toContainText('0 / 9');

    // También aparece en el calendario.
    await page.getByRole('link', { name: 'Calendario' }).click();
    await irASemanaDe(page, fecha);
    await expect(fichaClase(page, fecha)).toContainText('50 min');

    await page.getByRole('link', { name: 'Gestión · Clases' }).click();
    // Si se cancela la confirmación, la clase sigue ahí.
    const texto = await conConfirmacion(page, fila.getByRole('button', { name: 'Eliminar' }), false);
    expect(texto).toContain('17:45');
    await expect(fila).toHaveCount(1);
    await conConfirmacion(page, fila.getByRole('button', { name: 'Eliminar' }));
    await expect(fila).toHaveCount(0);
  });

  test('crear una clase sin profesor muestra el error de la API', async ({ page }) => {
    await page.goto('/gestion/clases');
    await page.getByLabel('Fecha').fill('2030-01-15');
    await page.getByLabel('Hora').fill('10:00');
    await page.getByRole('button', { name: 'Crear clase' }).click();

    await expect(page.locator('.aviso')).toContainText('al menos un profesor');
  });

  test('mira el calendario de un socio y ve sus reservas (solo lectura)', async ({ page }) => {
    const gestion = await Gestion.crear();
    const socio = await registrar(await contextoApi(), 'mirado');
    const fecha = enDias(4, 8, 20);
    const clase = await gestion.crearClase(fecha);
    await gestion.darBono(socio.id, 2);
    const api = await contextoApi();
    await api.post('https://localhost:7050/api/reservas', {
      data: { claseId: clase.id },
      headers: { Authorization: `Bearer ${socio.token}` },
    });

    await page.goto('/calendario');
    await page.getByLabel('Ver el calendario de').selectOption({ label: `${socio.nombre} (${socio.email})` });
    await irASemanaDe(page, fecha);

    const ficha = fichaClase(page, fecha);
    await expect(ficha.locator('.etiqueta-estado')).toHaveText('Reservada');
    await expect(ficha.getByRole('button', { name: 'Reservar' })).toHaveCount(0);
  });
});

test.describe('Gestión de clientes como Admin', () => {
  test.use({ storageState: ESTADO_ADMIN });

  test('da de alta un cliente sin perder la propia sesión', async ({ page }) => {
    const { admin } = usuariosBase();
    const s = Math.random().toString(36).slice(2, 8);

    await page.goto('/gestion/clientes');
    await page.getByRole('button', { name: 'Crear cliente' }).click();
    await page.getByLabel('Matrícula').fill(`alta-${s}`);
    await page.getByLabel('Nombre').fill(`Cliente Alta ${s}`);
    await page.getByLabel('Email').fill(`alta-${s}@e2e.test`);
    await page.getByLabel(/Contraseña/).fill('clave1234');
    await page.getByRole('button', { name: 'Crear', exact: true }).click();

    await expect(page.locator('.aviso')).toContainText('Cliente creado');
    const fila = page.locator('tbody tr').filter({ hasText: `alta-${s}@e2e.test` });
    await expect(fila).toHaveCount(1);

    // Sigue siendo el Admin (la respuesta del registro no pisa su token).
    await page.getByRole('link', { name: 'Perfil' }).click();
    await expect(page.locator('.tarjeta-perfil')).toContainText(admin.email);

    // Y lo borra desde el listado, tras confirmar.
    await page.getByRole('link', { name: 'Gestión · Clientes' }).click();
    await conConfirmacion(page, fila.getByRole('button', { name: 'Eliminar' }), false);
    await expect(fila).toHaveCount(1);
    expect(await conConfirmacion(page, fila.getByRole('button', { name: 'Eliminar' }))).toContain(`alta-${s}@e2e.test`);
    await expect(fila).toHaveCount(0);
  });

  test('ficha de cliente: membresía, bono en espera, rol y borrado', async ({ page }) => {
    const socio = await registrar(await contextoApi(), 'ficha');

    await page.goto('/gestion/clientes');
    await page.locator('tbody tr').filter({ hasText: socio.email }).getByRole('link').click();
    await expect(page.getByRole('heading', { name: socio.nombre })).toBeVisible();

    // Membresía
    await page.getByRole('button', { name: 'Crear membresía' }).click();
    await page.getByLabel('Tipo').selectOption('MemFit');
    await page.getByLabel('Créditos del periodo').fill('10');
    await page.getByLabel('Inicio').fill(isoDia(enDias(-1)));
    await page.getByLabel('Fin').fill(isoDia(enDias(30)));
    await page.getByRole('button', { name: 'Crear', exact: true }).click();
    await expect(page.locator('.aviso')).toContainText('Membresía creada');
    await expect(page.getByText('Créditos: 10 / 10')).toBeVisible();
    await expect(page.getByText('Tipo: Fit')).toBeVisible();

    // Bono comprado con membresía activa → en espera
    await page.getByRole('button', { name: 'Añadir bono' }).click();
    await page.getByLabel('Sesiones').fill('5');
    await page.getByLabel('Caduca').fill(isoDia(enDias(60)));
    await page.getByRole('button', { name: 'Crear', exact: true }).click();
    await expect(page.locator('.aviso')).toContainText('Bono creado en espera');
    const filaBono = page.locator('tbody tr').filter({ hasText: '5' }).filter({ hasText: 'En espera' });
    await expect(filaBono).toHaveCount(1);
    await expect(filaBono).toContainText('(provisional)');

    // Rol: ascender y revocar
    await page.getByRole('button', { name: 'Ascender a Profesor' }).click();
    await expect(page.locator('.tarjeta-perfil').first()).toContainText('Rol: Profesor');
    await conConfirmacion(page, page.getByRole('button', { name: 'Eliminar perfil' }));
    await expect(page.locator('.aviso')).toContainText('revoca primero ese rol');
    await page.getByRole('button', { name: 'Quitar rol (dejar en Socio)' }).click();
    await expect(page.locator('.tarjeta-perfil').first()).toContainText('Rol: Socio');

    // Bono y membresía: cancelar la confirmación no borra nada; aceptarla, sí.
    const eliminarBono = page.locator('tbody tr').filter({ hasText: 'En espera' }).getByRole('button', { name: 'Eliminar' });
    expect(await conConfirmacion(page, eliminarBono, false)).toContain('5 sesiones');
    await expect(eliminarBono).toHaveCount(1);
    await conConfirmacion(page, eliminarBono);
    await expect(page.getByText('Sin bonos.')).toBeVisible();
    await conConfirmacion(page, page.getByRole('button', { name: 'Eliminar membresía' }), false);
    await expect(page.getByText('Créditos: 10 / 10')).toBeVisible();
    await conConfirmacion(page, page.getByRole('button', { name: 'Eliminar membresía' }));
    await expect(page.getByRole('button', { name: 'Crear membresía' })).toBeVisible();

    // Borrado
    expect(await conConfirmacion(page, page.getByRole('button', { name: 'Eliminar perfil' }))).toContain(socio.nombre);
    await expect(page).toHaveURL(/\/gestion\/clientes$/);
    await expect(page.locator('tbody tr').filter({ hasText: socio.email })).toHaveCount(0);
  });
});

test.describe('Renovación de membresía como Admin', () => {
  test.use({ storageState: ESTADO_ADMIN });

  test('renueva antes de que acabe: la nueva queda para cuando termine la actual', async ({ page, browser }) => {
    const gestion = await Gestion.crear();
    const socio = await registrar(await contextoApi(), 'renueva');
    await gestion.darMembresia(socio.id, 8);

    await page.goto(`/gestion/clientes/${socio.id}`);
    await page.getByRole('button', { name: 'Renovar membresía' }).click();
    await expect(page.locator('form .aviso')).toContainText('empezará cuando acabe la membresía actual');
    // Propone el mismo tipo y créditos que la actual.
    await expect(page.getByLabel('Tipo')).toHaveValue('MemFit');
    await expect(page.getByLabel('Créditos del periodo')).toHaveValue('8');
    await page.getByLabel('Tipo').selectOption('MemPro');
    await page.getByLabel('Créditos del periodo').fill('12');
    await page.getByRole('button', { name: 'Crear', exact: true }).click();

    await expect(page.locator('.aviso').first()).toContainText('Membresía renovada');
    const renovacion = page.locator('.tarjeta-renovacion');
    await expect(renovacion).toContainText('Tipo: Pro');
    await expect(renovacion).toContainText('Créditos: 12');
    await expect(page.getByText('Créditos: 8 / 8')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Renovar membresía' })).toHaveCount(0);

    // El socio lo ve en su perfil.
    const contexto = await browser.newContext({ ignoreHTTPSErrors: true, locale: 'es-ES' });
    const paginaSocio = await contexto.newPage();
    await entrarPorUI(paginaSocio, socio.email, socio.password);
    await paginaSocio.getByRole('link', { name: 'Perfil' }).click();
    await expect(paginaSocio.locator('.tarjeta-perfil')).toContainText('Renovada: Pro');
    await contexto.close();

    expect(await conConfirmacion(page, renovacion.getByRole('button', { name: 'Eliminar renovación' }))).toContain('renovación');
    await expect(renovacion).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Renovar membresía' })).toBeVisible();
  });
});

function isoDia(fecha: Date): string {
  return `${fecha.getFullYear()}-${String(fecha.getMonth() + 1).padStart(2, '0')}-${String(fecha.getDate()).padStart(2, '0')}`;
}
