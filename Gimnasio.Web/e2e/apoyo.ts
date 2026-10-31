import { APIRequestContext, Locator, Page, expect, request, test as base } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

export const API = 'https://localhost:7050/api';
export const RUTA_USUARIOS = join(__dirname, '.auth', 'usuarios.json');
export const ESTADO_ADMIN = join(__dirname, '.auth', 'admin.json');
export const ESTADO_PROFESOR = join(__dirname, '.auth', 'profesor.json');

export interface Usuario {
  id: number;
  nombre: string;
  email: string;
  password: string;
  token: string;
}

/**
 * `test` con una comprobación automática: cualquier error de consola o excepción no
 * capturada en la página hace fallar la prueba. Los 4xx esperados (p. ej. reservar sin
 * crédito) los registra el navegador como "Failed to load resource", así que se ignoran.
 */
export const test = base.extend<{ erroresConsola: string[] }>({
  erroresConsola: [
    async ({ page }, use) => {
      const errores: string[] = [];
      page.on('pageerror', (e) => errores.push(`pageerror: ${e.message}`));
      page.on('console', (m) => {
        if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) errores.push(m.text());
      });
      await use(errores);
      expect(errores, 'errores en la consola del navegador').toEqual([]);
    },
    { auto: true },
  ],
});
export { expect };

/** Hora de pared local sin zona, igual que fechaLocalIso() del cliente. */
export function fechaLocal(fecha: Date): string {
  const d = (n: number) => String(n).padStart(2, '0');
  return `${fecha.getFullYear()}-${d(fecha.getMonth() + 1)}-${d(fecha.getDate())}T${d(fecha.getHours())}:${d(fecha.getMinutes())}:00`;
}

export function enDias(dias: number, hora = 10, minutos = 0): Date {
  const f = new Date();
  f.setDate(f.getDate() + dias);
  f.setHours(hora, minutos, 0, 0);
  return f;
}

export function usuariosBase(): { admin: Usuario; profesor: Usuario } {
  return JSON.parse(readFileSync(RUTA_USUARIOS, 'utf-8'));
}

export async function contextoApi(): Promise<APIRequestContext> {
  return request.newContext({ ignoreHTTPSErrors: true });
}

function sufijo(): string {
  return Math.random().toString(36).slice(2, 10);
}

export async function registrar(api: APIRequestContext, prefijo: string, password = 'clave1234'): Promise<Usuario> {
  const s = sufijo();
  const nombre = `${prefijo[0].toUpperCase()}${prefijo.slice(1)} ${s}`;
  const email = `${prefijo}-${s}@e2e.test`;
  const r = await api.post(`${API}/auth/registro`, {
    data: { matricula: `${prefijo}-${s}`, nombre, telefono: '600000000', email, password },
  });
  expect(r.ok(), await r.text()).toBeTruthy();
  const { token } = await r.json();
  const perfil = await (await api.get(`${API}/usuarios/me`, { headers: { Authorization: `Bearer ${token}` } })).json();
  return { id: perfil.id, nombre, email, password, token };
}

export async function login(api: APIRequestContext, email: string, password: string): Promise<string> {
  const r = await api.post(`${API}/auth/login`, { data: { email, password } });
  expect(r.ok(), await r.text()).toBeTruthy();
  return (await r.json()).token;
}

/** Atajos de gestión con el token del Admin. */
export class Gestion {
  constructor(
    private readonly api: APIRequestContext,
    private readonly tokenAdmin: string,
    private readonly profesorId: number,
  ) {}

  static async crear(): Promise<Gestion> {
    const { admin, profesor } = usuariosBase();
    const api = await contextoApi();
    return new Gestion(api, await login(api, admin.email, admin.password), profesor.id);
  }

  private async post(ruta: string, data: unknown) {
    const r = await this.api.post(`${API}${ruta}`, { data, headers: { Authorization: `Bearer ${this.tokenAdmin}` } });
    expect(r.ok(), await r.text()).toBeTruthy();
    return r.json();
  }

  crearClase(fecha: Date, aforoMaximo = 5): Promise<{ id: number }> {
    return this.post('/clases', { fechaHora: fechaLocal(fecha), aforoMaximo, duracionMinutos: 60, profesorIds: [this.profesorId] });
  }

  darBono(usuarioId: number, sesionesDisponibles: number) {
    return this.post('/bonos', { usuarioId, sesionesDisponibles, fechaCaducidad: fechaLocal(enDias(30, 23, 59)) });
  }

  darMembresia(usuarioId: number, creditos: number) {
    return this.post('/membresias', {
      usuarioId,
      nombreMembresia: 'MemFit',
      esIlimitada: false,
      creditosTotalesPeriodo: creditos,
      fechaInicioPeriodo: fechaLocal(enDias(-1, 0)),
      fechaFinPeriodo: fechaLocal(enDias(30, 23, 59)),
    });
  }
}

export async function entrarPorUI(page: Page, email: string, password: string): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Contraseña').fill(password);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/calendario$/);
}

/** Avanza el calendario semanal hasta la semana que contiene `fecha`. */
export async function irASemanaDe(page: Page, fecha: Date): Promise<void> {
  const lunes = (d: Date) => {
    const l = new Date(d);
    l.setHours(0, 0, 0, 0);
    l.setDate(l.getDate() - ((l.getDay() + 6) % 7));
    return l;
  };
  const semanas = Math.round((lunes(fecha).getTime() - lunes(new Date()).getTime()) / (7 * 24 * 3600 * 1000));
  for (let i = 0; i < semanas; i++) await page.getByRole('button', { name: 'Semana siguiente →' }).click();
}

/**
 * Pulsa un botón que pide confirmación con `confirm()` y acepta (o rechaza) el diálogo.
 * Devuelve el texto del diálogo para poder comprobarlo.
 */
export async function conConfirmacion(page: Page, boton: Locator, aceptar = true): Promise<string> {
  // El manejador va antes del click: con el diálogo abierto, el click no termina.
  let texto = '';
  page.once('dialog', (d) => {
    texto = d.message();
    void (aceptar ? d.accept() : d.dismiss());
  });
  await boton.click();
  expect(texto, 'se esperaba un diálogo de confirmación').not.toBe('');
  return texto;
}

/** La ficha de una clase en el calendario, localizada por su día y hora. */
export function fichaClase(page: Page, fecha: Date) {
  const hora = `${String(fecha.getHours()).padStart(2, '0')}:${String(fecha.getMinutes()).padStart(2, '0')}`;
  const diaMes = new Intl.DateTimeFormat('es', { day: 'numeric', month: 'short' }).format(fecha);
  return page
    .locator('.dia-calendario')
    .filter({ has: page.locator('.dia-calendario__fecha', { hasText: new RegExp(`^${diaMes}$`) }) })
    .locator('.clase-ficha')
    .filter({ hasText: `${hora} ·` });
}
