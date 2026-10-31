import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { UsuariosService } from '../../core/services/usuarios.service';
import { MembresiasService } from '../../core/services/membresias.service';
import { BonosService } from '../../core/services/bonos.service';
import { ReservasService } from '../../core/services/reservas.service';
import { PerfilUsuarioDto, Rol } from '../../core/models/usuario.models';
import { MembresiaResumenDto, NombreMembresia } from '../../core/models/membresia.models';
import { BonoResumenDto } from '../../core/models/bono.models';
import { ReservaResumenDto } from '../../core/models/reserva.models';
import { fechaLocalIso } from '../../core/utils/fecha.util';
import { ETIQUETA_ESTADO_RESERVA, ETIQUETA_MEMBRESIA, claseEstadoReserva } from '../../core/utils/etiquetas';

@Component({
  imports: [DatePipe, FormsModule, RouterLink],
  selector: 'app-cliente-detalle',
  styleUrl: './cliente-detalle.scss',
  templateUrl: './cliente-detalle.html',
})
export class ClienteDetalle implements OnInit {
  usuarioId = 0;
  readonly perfil = signal<PerfilUsuarioDto | null>(null);
  readonly membresia = signal<MembresiaResumenDto | null>(null);
  readonly bonos = signal<BonoResumenDto[]>([]);
  readonly reservas = signal<ReservaResumenDto[]>([]);
  readonly cargando = signal(true);
  readonly mensaje = signal<string | null>(null);
  readonly etiquetaMembresia = ETIQUETA_MEMBRESIA;
  readonly etiquetaEstado = ETIQUETA_ESTADO_RESERVA;
  readonly claseEstado = claseEstadoReserva;

  editandoPerfil = false;
  nombreEditado = '';
  telefonoEditado = '';

  mostrarFormMembresia = false;
  /** Membresía que se está editando (la actual o la renovación); null al crear o renovar. */
  membresiaEditada: MembresiaResumenDto | null = null;
  nombreMembresia: NombreMembresia = 'MemFit';
  esIlimitada = false;
  creditosTotalesPeriodo = 8;
  creditosDisponibles = 8;
  fechaInicioPeriodo = '';
  fechaFinPeriodo = '';

  mostrarFormBono = false;
  sesionesDisponibles = 10;
  fechaCaducidadBono = '';

  constructor(
    readonly authService: AuthService,
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly usuariosService: UsuariosService,
    private readonly membresiasService: MembresiasService,
    private readonly bonosService: BonosService,
    private readonly reservasService: ReservasService,
  ) {}

  ngOnInit(): void {
    this.usuarioId = Number(this.route.snapshot.paramMap.get('id'));
    this.cargarTodo();
  }

  private cargarTodo(): void {
    this.cargando.set(true);
    this.usuariosService.obtener(this.usuarioId).subscribe((perfil) => this.perfil.set(perfil));
    this.membresiasService.porUsuario(this.usuarioId).subscribe({
      next: (m) => this.membresia.set(m),
      error: () => this.membresia.set(null),
    });
    this.bonosService.porUsuario(this.usuarioId).subscribe((b) => this.bonos.set(b));
    this.reservasService.porUsuario(this.usuarioId).subscribe({
      next: (r) => {
        this.reservas.set(r);
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
  }

  eliminarUsuario(): void {
    const nombre = this.perfil()?.nombre ?? 'este cliente';
    if (!confirm(`¿Eliminar el perfil de ${nombre}? Se borrarán también sus reservas, membresía y bonos.`)) return;
    this.mensaje.set(null);
    this.usuariosService.eliminar(this.usuarioId).subscribe({
      next: () => this.router.navigate(['/gestion/clientes']),
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido eliminar el usuario'),
    });
  }

  iniciarEdicionPerfil(): void {
    const actual = this.perfil();
    if (!actual) return;

    this.nombreEditado = actual.nombre;
    this.telefonoEditado = actual.telefono ?? '';
    this.editandoPerfil = true;
  }

  guardarPerfil(): void {
    this.mensaje.set(null);
    this.usuariosService
      .actualizarPerfil(this.usuarioId, { nombre: this.nombreEditado, telefono: this.telefonoEditado })
      .subscribe({
        next: (respuesta) => {
          this.mensaje.set(respuesta.mensaje);
          this.editandoPerfil = false;
          const actual = this.perfil();
          if (actual) this.perfil.set({ ...actual, nombre: this.nombreEditado, telefono: this.telefonoEditado || null });
        },
        error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido actualizar el perfil'),
      });
  }

  cambiarRol(rol: Rol): void {
    this.mensaje.set(null);
    this.usuariosService.cambiarRol(this.usuarioId, { rol }).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.cargarTodo();
      },
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido cambiar el rol'),
    });
  }

  caducada(membresia: MembresiaResumenDto): boolean {
    return !membresia.enEspera && new Date(membresia.fechaFinPeriodo) < new Date();
  }

  /** Alta o renovación: propone el mismo tipo y créditos que la actual, un mes desde que acabe. */
  iniciarCreacionMembresia(): void {
    const actual = this.membresia();
    const inicio = actual && !this.caducada(actual) ? new Date(actual.fechaFinPeriodo) : new Date();
    const fin = new Date(inicio);
    fin.setMonth(fin.getMonth() + 1);

    this.membresiaEditada = null;
    this.nombreMembresia = actual?.nombreMembresia ?? 'MemFit';
    this.esIlimitada = actual?.esIlimitada ?? false;
    this.creditosTotalesPeriodo = actual?.creditosTotalesPeriodo ?? 8;
    this.creditosDisponibles = this.creditosTotalesPeriodo;
    this.fechaInicioPeriodo = fechaLocalIso(inicio).slice(0, 10);
    this.fechaFinPeriodo = fechaLocalIso(fin).slice(0, 10);
    this.mostrarFormMembresia = true;
  }

  iniciarEdicionMembresia(membresia: MembresiaResumenDto): void {
    this.membresiaEditada = membresia;
    this.nombreMembresia = membresia.nombreMembresia;
    this.esIlimitada = membresia.esIlimitada;
    this.creditosTotalesPeriodo = membresia.creditosTotalesPeriodo ?? 8;
    this.creditosDisponibles = membresia.creditosDisponibles ?? 0;
    this.fechaInicioPeriodo = membresia.fechaInicioPeriodo.slice(0, 10);
    this.fechaFinPeriodo = membresia.fechaFinPeriodo.slice(0, 10);
    this.mostrarFormMembresia = true;
  }

  private recargarMembresiaYBonos(): void {
    this.membresiasService.porUsuario(this.usuarioId).subscribe({
      next: (m) => this.membresia.set(m),
      error: () => this.membresia.set(null),
    });
    // Si se ha agotado o borrado la membresía, los bonos en espera habrán arrancado.
    this.bonosService.porUsuario(this.usuarioId).subscribe((b) => this.bonos.set(b));
  }

  guardarMembresia(): void {
    this.mensaje.set(null);
    const editada = this.membresiaEditada;

    if (editada == null) {
      const renovando = this.membresia() != null && !this.caducada(this.membresia()!);
      this.membresiasService
        .crear({
          usuarioId: this.usuarioId,
          nombreMembresia: this.nombreMembresia,
          esIlimitada: this.esIlimitada,
          creditosTotalesPeriodo: this.esIlimitada ? undefined : this.creditosTotalesPeriodo,
          fechaInicioPeriodo: `${this.fechaInicioPeriodo}T00:00:00`,
          fechaFinPeriodo: `${this.fechaFinPeriodo}T23:59:59`,
        })
        .subscribe({
          next: (m) => {
            this.mostrarFormMembresia = false;
            this.mensaje.set(
              renovando
                ? `Membresía renovada: empezará el ${new Date(m.fechaInicioPeriodo).toLocaleDateString('es')}, cuando acabe la actual`
                : m.enEspera
                  ? 'Membresía creada en espera: su periodo empezará cuando se agote el bono'
                  : 'Membresía creada',
            );
            this.recargarMembresiaYBonos();
          },
          error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido crear la membresía'),
        });
      return;
    }

    this.membresiasService
      .actualizar(editada.id, {
        nombreMembresia: this.nombreMembresia,
        esIlimitada: this.esIlimitada,
        creditosTotalesPeriodo: this.esIlimitada ? undefined : this.creditosTotalesPeriodo,
        creditosDisponibles: this.esIlimitada ? undefined : this.creditosDisponibles,
        fechaInicioPeriodo: `${this.fechaInicioPeriodo}T00:00:00`,
        fechaFinPeriodo: `${this.fechaFinPeriodo}T23:59:59`,
      })
      .subscribe({
        next: (respuesta) => {
          this.mostrarFormMembresia = false;
          this.mensaje.set(respuesta.mensaje);
          this.recargarMembresiaYBonos();
        },
        error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido actualizar la membresía'),
      });
  }

  eliminarMembresia(membresia: MembresiaResumenDto): void {
    const esRenovacion = membresia.id === this.membresia()?.renovacion?.id;
    const pregunta = esRenovacion
      ? '¿Eliminar la renovación pendiente? No se puede deshacer.'
      : this.membresia()?.renovacion
        ? '¿Eliminar la membresía actual? La renovación empezará ya. No se puede deshacer.'
        : '¿Eliminar la membresía de este cliente? No se puede deshacer.';
    if (!confirm(pregunta)) return;

    this.membresiasService.eliminar(membresia.id).subscribe({
      next: () => {
        this.mensaje.set(esRenovacion ? 'Renovación eliminada' : 'Membresía eliminada');
        this.recargarMembresiaYBonos();
      },
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido eliminar la membresía'),
    });
  }

  crearBono(): void {
    this.mensaje.set(null);
    this.bonosService
      .crear({
        usuarioId: this.usuarioId,
        sesionesDisponibles: this.sesionesDisponibles,
        fechaCaducidad: `${this.fechaCaducidadBono}T23:59:59`,
      })
      .subscribe({
        next: (bono) => {
          this.mostrarFormBono = false;
          this.mensaje.set(bono.enEspera ? 'Bono creado en espera: se empezará a usar cuando se agote la membresía' : 'Bono creado');
          this.bonosService.porUsuario(this.usuarioId).subscribe((b) => this.bonos.set(b));
        },
        error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido crear el bono'),
      });
  }

  eliminarBono(bono: BonoResumenDto): void {
    const sesiones = `${bono.sesionesDisponibles} ${bono.sesionesDisponibles === 1 ? 'sesión' : 'sesiones'}`;
    if (!confirm(`¿Eliminar el bono de ${sesiones}? No se puede deshacer.`)) return;
    this.bonosService.eliminar(bono.id).subscribe({
      next: () => {
        this.bonos.set(this.bonos().filter((b) => b.id !== bono.id));
        // Si era el bono que se estaba gastando, la membresía en espera habrá arrancado.
        this.membresiasService.porUsuario(this.usuarioId).subscribe({
          next: (m) => this.membresia.set(m),
          error: () => this.membresia.set(null),
        });
      },
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido eliminar el bono'),
    });
  }

  cancelarReserva(reserva: ReservaResumenDto): void {
    this.reservasService.cancelar(reserva.id).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.reservasService.porUsuario(this.usuarioId).subscribe((r) => this.reservas.set(r));
      },
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido cancelar la reserva'),
    });
  }
}
