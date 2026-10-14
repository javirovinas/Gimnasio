export interface BonoResumenDto {
  id: number;
  usuarioId: number;
  sesionesDisponibles: number;
  fechaCaducidad: string;
}

export interface CrearBonoDto {
  usuarioId: number;
  sesionesDisponibles: number;
  fechaCaducidad: string;
}
