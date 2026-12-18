import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  templateUrl: './login.component.html',
  styleUrl: './login.component.css'
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly expired = inject(ActivatedRoute).snapshot.queryParamMap.has('expired');
  readonly busy = signal(false);
  readonly error = signal('');
  login = '';
  password = '';

  async submit(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      await this.auth.login(this.login, this.password);
      this.password = '';
      await this.router.navigateByUrl('/lessons', { replaceUrl: true });
    } catch (error) {
      this.error.set(error instanceof HttpErrorResponse && error.status === 401
        ? 'Неверный логин или пароль.' : 'Не удалось войти. Проверьте соединение и повторите попытку.');
    } finally { this.busy.set(false); }
  }
}
