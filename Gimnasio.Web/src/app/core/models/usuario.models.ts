export type Rol = 'Socio' | 'Profesor' | 'Admin';

export interface PerfilUsuarioDto {
  id: number;
  matricula: string;
  nombre: string;
  telefono: string | null;
  email: string;
  rol: Rol;
  tipoMembresia: string | null;
  creditosDisponibles: number;
  vencimientoMembresia: string | null;
  tipoRenovacion: string | null;
  inicioRenovacion: string | null;
}

export interface ActualizarPerfilDto {
  nombre?: string;
  telefono?: string;
}

export interface CambiarRolDto {
  rol: Rol;
}
