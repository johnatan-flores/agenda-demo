import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService, mensagemDeErro } from '../core/api.service';
import { AuthService } from '../core/auth';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink],
  template: `
    <main class="caixa">
      <a class="marca" routerLink="/">navalha<span>&amp;</span>flor</a>
      <h1>Painel da recepção</h1>
      <p class="sub">Agenda do dia, status dos clientes, bloqueios e serviços.</p>

      <div class="demo">
        <strong>Acesso de demonstração</strong>
        <span>E-mail: <code>demo&#64;jfstudio.com.br</code></span>
        <span>Senha: <code>demo1234</code></span>
        <button type="button" class="btn btn-sm" (click)="preencher()">Preencher para mim</button>
      </div>

      <form (ngSubmit)="entrar()" class="form">
        @if (erro()) { <p class="erro" role="alert">{{ erro() }}</p> }
        <div class="campo">
          <label for="email">E-mail</label>
          <input id="email" name="email" type="email" [(ngModel)]="email" autocomplete="username" required>
        </div>
        <div class="campo">
          <label for="senha">Senha</label>
          <input id="senha" name="senha" type="password" [(ngModel)]="senha" autocomplete="current-password" required>
        </div>
        <button class="btn btn-p" type="submit" [disabled]="carregando() || !email || !senha">
          {{ carregando() ? 'Entrando…' : 'Entrar' }}
        </button>
      </form>
      <a class="volta" routerLink="/">← Voltar para o agendamento</a>
    </main>
  `,
  styles: `
    .caixa { width: min(420px, 100% - 40px); margin: 56px auto; display: grid; gap: 18px; }
    .marca { font-family: var(--display); font-weight: 800; font-size: 22px; color: var(--ink); text-decoration: none; }
    .marca span { color: var(--accent); }
    h1 { font-size: 34px; }
    .sub { color: var(--muted); margin: -8px 0 0; }
    .demo { display: grid; gap: 4px; background: #2e2118; border: 1px dashed var(--accent); border-radius: 14px; padding: 14px 16px; font-size: 14px; }
    .demo strong { color: var(--accent); }
    .demo .btn { justify-self: start; margin-top: 8px; }
    code { font-size: 14px; color: var(--ink); }
    .form { display: grid; gap: 14px; background: var(--card); border: 1px solid var(--line); border-radius: var(--radius); padding: 22px; }
    .volta { color: var(--muted); font-size: 14px; }
  `,
})
export class LoginComponent {
  private api = inject(ApiService);
  private auth = inject(AuthService);
  private router = inject(Router);
  email = '';
  senha = '';
  carregando = signal(false);
  erro = signal<string | null>(null);

  constructor() {
    if (this.auth.logado()) this.router.navigateByUrl('/painel');
  }

  preencher() {
    this.email = 'demo@jfstudio.com.br';
    this.senha = 'demo1234';
  }

  entrar() {
    this.carregando.set(true);
    this.erro.set(null);
    this.api.login(this.email, this.senha).subscribe({
      next: (r) => { this.auth.guardar(r.token); this.router.navigateByUrl('/painel'); },
      error: (e) => { this.erro.set(mensagemDeErro(e)); this.carregando.set(false); },
    });
  }
}
