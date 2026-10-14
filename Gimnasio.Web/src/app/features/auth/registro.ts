import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

@Component({
  imports: [FormsModule, RouterLink],
  selector: 'app-registro',
  styleUrl: './registro.scss',
  templateUrl: './registro.html',
})
export class Registro {
  matricula = '';
  nombre = '';
  telefono = '';
  email = '';
  password = '';
  readonly error = signal<string | null>(null);
  readonly cargando = signal(false);

  constructor(
    private readonly authService: AuthService,
    private readonly router: Router,
  ) {}

  enviar(): void {
    this.error.set(null);
    this.cargando.set(true);

    this.authService
      .registrar({
        matricula: this.matricula,
        nombre: this.nombre,
        telefono: this.telefono || undefined,
        email: this.email,
        password: this.password,
      })
      .subscribe({
        next: () => {
          this.cargando.set(false);
          this.router.navigate(['/calendario']);
        },
        error: (err) => {
          this.cargando.set(false);
          this.error.set(err?.error?.mensaje ?? 'No se ha podido completar el registro');
        },
      });
  }
}
