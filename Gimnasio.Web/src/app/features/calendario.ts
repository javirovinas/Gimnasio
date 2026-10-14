import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../core/services/auth.service';
import { ClasesService } from '../core/services/clases.service';
import { ReservasService } from '../core/services/reservas.service';
import { UsuariosService } from '../core/services/usuarios.service';
import { ClaseResumenDto } from '../core/models/clase.models';
import { PerfilUsuarioDto } from '../core/models/usuario.models';
import { fechaLocalIso } from '../core/utils/fecha.util';

interface DiaCalendario {
  fecha: Date;
  clases: ClaseResumenDto[];
}

@Component({
  imports: [DatePipe, FormsModule],
  selector: 'app-calendario',
  styleUrl: './calendario.scss',
  templateUrl: './calendario.html',
})
export class Calendario implements OnInit {
  readonly dias = signal<DiaCalendario[]>([]);
  readonly cargando = signal(true);
  readonly mensaje = signal<string | null>(null);
  readonly reservandoId = signal<number | null>(null);
  readonly inicioSemana = signal<Date>(this.lunesDeLaSemana(new Date()));

  /** Solo Admin/Profesor pueden mirar el calendario de otro usuario; para un Socio esto nunca se rellena. */
  readonly usuarios = signal<PerfilUsuarioDto[]>([]);
  readonly cargandoReservasAjenas = signal(false);
  usuarioSeleccionadoId: number | 'yo' = 'yo';
  private clasesReservadasPorUsuarioAjeno = new Set<number>();

  constructor(
    readonly authService: AuthService,
    private readonly clasesService: ClasesService,
    private readonly reservasService: ReservasService,
    private readonly usuariosService: UsuariosService,
  ) {}

  ngOnInit(): void {
    this.cargarSemana();

    if (this.authService.rol() === 'Admin' || this.authService.rol() === 'Profesor') {
      this.usuariosService.listar().subscribe((usuarios) => this.usuarios.set(usuarios));
    }
  }

  private lunesDeLaSemana(fecha: Date): Date {
    const copia = new Date(fecha);
    const diaSemana = copia.getDay(); // 0 = domingo ... 6 = sábado
    const offset = diaSemana === 0 ? -6 : 1 - diaSemana;
    copia.setDate(copia.getDate() + offset);
    copia.setHours(0, 0, 0, 0);
    return copia;
  }

  private cargarSemana(): void {
    this.cargando.set(true);
    const inicio = this.inicioSemana();
    const fin = new Date(inicio);
    fin.setDate(inicio.getDate() + 6);
    fin.setHours(23, 59, 59, 0);

    this.clasesService.calendario(fechaLocalIso(inicio), fechaLocalIso(fin)).subscribe({
      next: (clases) => {
        this.agruparPorDia(clases);
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
  }

  private agruparPorDia(clases: ClaseResumenDto[]): void {
    const inicio = this.inicioSemana();
    const dias: DiaCalendario[] = [];

    for (let i = 0; i < 7; i++) {
      const fecha = new Date(inicio);
      fecha.setDate(inicio.getDate() + i);

      const clasesDelDia = clases
        .filter((c) => this.esMismoDia(new Date(c.fechaHora), fecha))
        .sort((a, b) => a.fechaHora.localeCompare(b.fechaHora));

      dias.push({ fecha, clases: clasesDelDia });
    }

    this.dias.set(dias);
  }

  private esMismoDia(a: Date, b: Date): boolean {
    return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
  }

  esHoy(fecha: Date): boolean {
    return this.esMismoDia(fecha, new Date());
  }

  semanaAnterior(): void {
    const nueva = new Date(this.inicioSemana());
    nueva.setDate(nueva.getDate() - 7);
    this.inicioSemana.set(nueva);
    this.cargarSemana();
  }

  semanaSiguiente(): void {
    const nueva = new Date(this.inicioSemana());
    nueva.setDate(nueva.getDate() + 7);
    this.inicioSemana.set(nueva);
    this.cargarSemana();
  }

  irAHoy(): void {
    this.inicioSemana.set(this.lunesDeLaSemana(new Date()));
    this.cargarSemana();
  }

  cambiarUsuarioSeleccionado(): void {
    this.mensaje.set(null);
    if (this.usuarioSeleccionadoId === 'yo') {
      this.clasesReservadasPorUsuarioAjeno = new Set();
      return;
    }

    this.cargandoReservasAjenas.set(true);
    this.reservasService.porUsuario(this.usuarioSeleccionadoId).subscribe({
      next: (reservas) => {
        this.clasesReservadasPorUsuarioAjeno = new Set(
          reservas.filter((r) => r.estadoReserva === 'Activa').map((r) => r.claseId),
        );
        this.cargandoReservasAjenas.set(false);
      },
      error: () => this.cargandoReservasAjenas.set(false),
    });
  }

  /** true si se está mirando el calendario propio (nadie seleccionado en el desplegable). */
  esMiPropioCalendario(): boolean {
    return this.usuarioSeleccionadoId === 'yo';
  }

  tieneReservaElUsuarioSeleccionado(clase: ClaseResumenDto): boolean {
    return this.clasesReservadasPorUsuarioAjeno.has(clase.id);
  }

  reservar(clase: ClaseResumenDto): void {
    this.mensaje.set(null);
    this.reservandoId.set(clase.id);

    this.reservasService.crear(clase.id).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.reservandoId.set(null);
        this.cargarSemana();
      },
      error: (err) => {
        this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido crear la reserva');
        this.reservandoId.set(null);
      },
    });
  }
}
