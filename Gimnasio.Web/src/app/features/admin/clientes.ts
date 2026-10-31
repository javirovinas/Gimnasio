import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { UsuariosService } from '../../core/services/usuarios.service';
import { PerfilUsuarioDto } from '../../core/models/usuario.models';

@Component({
  imports: [FormsModule, RouterLink],
  selector: 'app-clientes',
  styleUrl: './clientes.scss',
  templateUrl: './clientes.html',
})
export class Clientes implements OnInit {
  readonly usuarios = signal<PerfilUsuarioDto[]>([]);
  readonly cargando = signal(true);
  readonly guardando = signal(false);
  readonly mensaje = signal<string | null>(null);

  mostrarFormCrear = false;
  matricula = '';
  nombre = '';
  telefono = '';
  email = '';
  password = '';

  constructor(
    readonly authService: AuthService,
    private readonly usuariosService: UsuariosService,
  ) {}

  ngOnInit(): void {
    this.cargar();
  }

  private cargar(): void {
    this.cargando.set(true);
    this.usuariosService.listar().subscribe({
      next: (usuarios) => {
        this.usuarios.set(usuarios);
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
  }

  iniciarCreacion(): void {
    this.matricula = '';
    this.nombre = '';
    this.telefono = '';
    this.email = '';
    this.password = '';
    this.mostrarFormCrear = true;
  }

  crearCliente(): void {
    this.mensaje.set(null);
    this.guardando.set(true);

    this.usuariosService
      .crearCliente({
        matricula: this.matricula,
        nombre: this.nombre,
        telefono: this.telefono || undefined,
        email: this.email,
        password: this.password,
      })
      .subscribe({
        next: () => {
          this.mensaje.set('Cliente creado');
          this.guardando.set(false);
          this.mostrarFormCrear = false;
          this.cargar();
        },
        error: (err) => {
          this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido crear el cliente');
          this.guardando.set(false);
        },
      });
  }

  eliminar(usuario: PerfilUsuarioDto): void {
    if (!confirm(`¿Eliminar el perfil de ${usuario.nombre} (${usuario.email})? Se borrarán también sus reservas, membresía y bonos.`)) return;
    this.mensaje.set(null);
    this.usuariosService.eliminar(usuario.id).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.cargar();
      },
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido eliminar el usuario'),
    });
  }
}
