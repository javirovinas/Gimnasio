import { test as setup, expect } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';
import { API, ESTADO_ADMIN, ESTADO_PROFESOR, RUTA_USUARIOS, contextoApi, entrarPorUI, registrar } from './apoyo';

// La BD de pruebas está vacía (la recrea arrancar-api.mjs): el primer registro es el Admin.
setup('registrar Admin y Profesor y guardar sus sesiones', async ({ page }) => {
  const api = await contextoApi();
  const admin = await registrar(api, 'admin');
  const profesor = await registrar(api, 'profesor');

  const promocion = await api.put(`${API}/usuarios/${profesor.id}/rol`, {
    data: { rol: 'Profesor' },
    headers: { Authorization: `Bearer ${admin.token}` },
  });
  expect(promocion.ok(), await promocion.text()).toBeTruthy();

  mkdirSync(dirname(RUTA_USUARIOS), { recursive: true });
  writeFileSync(RUTA_USUARIOS, JSON.stringify({ admin, profesor }, null, 2));

  // Sesiones reales por la UI (token y refresh en localStorage) para reutilizarlas.
  await entrarPorUI(page, admin.email, admin.password);
  await page.context().storageState({ path: ESTADO_ADMIN });

  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await entrarPorUI(page, profesor.email, profesor.password);
  await page.context().storageState({ path: ESTADO_PROFESOR });
});
