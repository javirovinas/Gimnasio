/**
 * Formatea una fecha como hora local "de pared" (YYYY-MM-DDTHH:mm:ss), sin sufijo de
 * zona horaria. La API no gestiona zonas horarias (todo se guarda como
 * "timestamp without time zone"); Date.toISOString() convierte a UTC y desplazaría la
 * hora según el huso del navegador, así que no sirve aquí.
 */
export function fechaLocalIso(fecha: Date): string {
  const dosDigitos = (n: number) => n.toString().padStart(2, '0');

  const anio = fecha.getFullYear();
  const mes = dosDigitos(fecha.getMonth() + 1);
  const dia = dosDigitos(fecha.getDate());
  const horas = dosDigitos(fecha.getHours());
  const minutos = dosDigitos(fecha.getMinutes());
  const segundos = dosDigitos(fecha.getSeconds());

  return `${anio}-${mes}-${dia}T${horas}:${minutos}:${segundos}`;
}
