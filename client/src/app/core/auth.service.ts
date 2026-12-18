import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, firstValueFrom, throwError } from 'rxjs';

export interface Session {
  token: string;
  role: 'student' | 'editor';
  login: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly active = signal<Session | null>(null);
  readonly session = this.active.asReadonly();
  readonly editor = computed(() => this.active()?.role === 'editor');

  async login(login: string, password: string): Promise<void> {
    const session = await firstValueFrom(this.http.post<Session>('/api/auth/login', { login, password }));
    this.active.set(session);
  }

  logout(): void { this.active.set(null); }
}

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.session()?.token;
  if (!token || !request.url.startsWith('/api/') || request.url === '/api/auth/login') return next(request);
  const authorized = request.clone({ setHeaders: { Authorization: 'Bearer ' + token } });
  return next(authorized).pipe(
    catchError((error: HttpErrorResponse) => {
      // Запоздалый ответ от старой сессии не должен прервать новый вход.
      if (error.status === 401 && auth.session()?.token === token) {
        auth.logout();
        void router.navigate(['/login'], { queryParams: { expired: 1 } });
      }
      return throwError(() => error);
    })
  );
};

export const signedIn: CanActivateFn = () =>
  !!inject(AuthService).session() || inject(Router).createUrlTree(['/login']);

export const editorOnly: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.editor() || inject(Router).createUrlTree([auth.session() ? '/lessons' : '/login']);
};
