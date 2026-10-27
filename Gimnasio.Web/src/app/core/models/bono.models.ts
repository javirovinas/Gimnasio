export interface BonoResumenDto {
  id: number;
  usuarioId: number;
  sesionesDisponibles: number;
  fechaCaducidad: string;
  /** Comprado con una membresía vigente: no se gasta hasta que se agote; su caducidad se desplazará. */
  enEspera: boolean;
}

export interface CrearBonoDto {
  usuarioId: number;
  sesionesDisponibles: number;
  fechaCaducidad: string;
}
