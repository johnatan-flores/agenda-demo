import { HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { tap } from 'rxjs';

const CHAVE = 'agenda-demo:token';

function lerToken(): string | null {
  try {
    const t = sessionStorage.getItem(CHAVE);
    if (!t) return null;
    const exp = JSON.parse(atob(t.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))).exp as number;
    return exp * 1000 > Date.now() ? t : null;
  } catch {
    return null;
  }
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private router = inject(Router);
  readonly token = signal<string | null>(lerToken());
  readonly logado = computed(() => !!this.token());

  guardar(token: string) {
    try { sessionStorage.setItem(CHAVE, token); } catch { /* navegação privada */ }
    this.token.set(token);
  }

  sair() {
    try { sessionStorage.removeItem(CHAVE); } catch { /* ignore */ }
    this.token.set(null);
    this.router.navigateByUrl('/painel/login');
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const t = auth.token();
  const r = t && req.url.startsWith('/api/admin') ? req.clone({ setHeaders: { Authorization: `Bearer ${t}` } }) : req;
  return next(r).pipe(tap({ error: (e) => { if (e?.status === 401 && r !== req) auth.sair(); } }));
};

export const painelGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.logado() ? true : inject(Router).parseUrl('/painel/login');
};
