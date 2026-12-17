import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService, mensagemDeErro } from '../core/api.service';
import { Confirmacao, Dia, Profissional, Servico } from '../core/modelos';
import { diaMes, reais, semanaCurta, semanaLonga } from '../core/datas';

/** WhatsApp fictício da barbearia de demonstração (número da JF Studio para quem quiser falar sobre o projeto). */
const WHATS_NEGOCIO = '5511983739047';

type Passo = 1 | 2 | 3 | 4 | 5;

@Component({
  selector: 'app-agendar',
  imports: [FormsModule, RouterLink],
  templateUrl: './agendar.component.html',
  styleUrl: './agendar.component.css',
})
export class AgendarComponent {
  private api = inject(ApiService);
  readonly reais = reais;
  readonly semanaCurta = semanaCurta;
  readonly diaMes = diaMes;

  passo = signal<Passo>(1);
  carregando = signal(false);
  erro = signal<string | null>(null);

  servicos = signal<Servico[]>([]);
  categoria = signal<string>('Cabelo');
  categorias = computed(() => [...new Set(this.servicos().map((s) => s.categoria))].sort((a, b) => this.ordem(a) - this.ordem(b)));
  servicosDaCategoria = computed(() => this.servicos().filter((s) => s.categoria === this.categoria()));

  profissionais = signal<Profissional[]>([]);
  dias = signal<Dia[]>([]);
  horarios = signal<string[] | null>(null);

  servico = signal<Servico | null>(null);
  profissional = signal<Profissional | null>(null);
  dia = signal<string | null>(null);
  horario = signal<string | null>(null);
  nome = '';
  whatsapp = '';

  confirmacao = signal<Confirmacao | null>(null);

  constructor() {
    this.carregando.set(true);
    this.api.servicos().subscribe({
      next: (s) => { this.servicos.set(s); this.carregando.set(false); },
      error: (e) => { this.erro.set(mensagemDeErro(e)); this.carregando.set(false); },
    });
  }

  private ordem(c: string) { return ['Cabelo', 'Barba', 'Unhas'].indexOf(c) + 1 || 9; }

  escolherServico(s: Servico) {
    this.servico.set(s);
    this.profissional.set(null);
    this.dia.set(null);
    this.horario.set(null);
    this.erro.set(null);
    this.api.profissionais(s.id).subscribe({
      next: (p) => {
        this.profissionais.set(p);
        if (p.length === 1) this.escolherProfissional(p[0]);
        else this.ir(2);
      },
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }

  escolherProfissional(p: Profissional) {
    this.profissional.set(p);
    this.dia.set(null);
    this.horario.set(null);
    this.dias.set([]);
    this.ir(3);
    this.api.dias(p.id, this.servico()!.id).subscribe({
      next: (d) => {
        this.dias.set(d);
        const primeiro = d.find((x) => x.livres > 0);
        if (primeiro) this.escolherDia(primeiro.data);
      },
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }

  escolherDia(data: string) {
    this.dia.set(data);
    this.horario.set(null);
    this.horarios.set(null);
    this.api.horarios(this.profissional()!.id, this.servico()!.id, data).subscribe({
      next: (h) => this.horarios.set(h),
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }

  escolherHorario(h: string) {
    this.horario.set(h);
    this.ir(4);
  }

  ir(p: Passo) {
    this.erro.set(null);
    this.passo.set(p);
    queueMicrotask(() => document.getElementById('etapa')?.scrollIntoView({ behavior: 'smooth', block: 'start' }));
  }

  voltar() {
    const p = this.passo();
    if (p === 3 && this.profissionais().length === 1) this.ir(1);
    else if (p > 1 && p < 5) this.ir((p - 1) as Passo);
  }

  formatarWhats() {
    const d = this.whatsapp.replace(/\D/g, '').slice(0, 11);
    if (d.length <= 2) this.whatsapp = d;
    else if (d.length <= 6) this.whatsapp = `(${d.slice(0, 2)}) ${d.slice(2)}`;
    else if (d.length <= 10) this.whatsapp = `(${d.slice(0, 2)}) ${d.slice(2, 6)}-${d.slice(6)}`;
    else this.whatsapp = `(${d.slice(0, 2)}) ${d.slice(2, 7)}-${d.slice(7)}`;
  }

  get dadosValidos() {
    const n = this.whatsapp.replace(/\D/g, '').length;
    return this.nome.trim().length >= 2 && n >= 10 && n <= 11;
  }

  confirmar() {
    if (!this.dadosValidos || this.carregando()) return;
    this.carregando.set(true);
    this.erro.set(null);
    this.api.agendar({
      profissionalId: this.profissional()!.id,
      servicoId: this.servico()!.id,
      inicio: `${this.dia()}T${this.horario()}`,
      nome: this.nome.trim(),
      whatsapp: this.whatsapp,
    }).subscribe({
      next: (c) => { this.confirmacao.set(c); this.carregando.set(false); this.ir(5); },
      error: (e) => {
        this.carregando.set(false);
        this.erro.set(mensagemDeErro(e));
        if (e?.status === 409) { this.escolherDia(this.dia()!); this.passo.set(3); }
      },
    });
  }

  linkWhats = computed(() => {
    const c = this.confirmacao();
    if (!c) return '';
    const data = c.inicio.slice(0, 10);
    const texto =
      `Olá! Acabei de agendar pelo site:\n` +
      `• ${c.servico} com ${c.profissional}\n` +
      `• ${semanaLonga(data)}, ${diaMes(data)} às ${c.inicio.slice(11, 16)}\n` +
      `• Código ${c.codigo}\n` +
      `Nome: ${c.cliente}`;
    return `https://wa.me/${WHATS_NEGOCIO}?text=${encodeURIComponent(texto)}`;
  });

  novo() {
    this.servico.set(null);
    this.profissional.set(null);
    this.dia.set(null);
    this.horario.set(null);
    this.confirmacao.set(null);
    this.nome = '';
    this.whatsapp = '';
    this.ir(1);
  }

  turno(h: string) {
    const x = +h.slice(0, 2);
    return x < 12 ? 'Manhã' : x < 18 ? 'Tarde' : 'Noite';
  }
  porTurno = computed(() => {
    const h = this.horarios() ?? [];
    return ['Manhã', 'Tarde', 'Noite'].map((t) => ({ turno: t, lista: h.filter((x) => this.turno(x) === t) })).filter((g) => g.lista.length);
  });

  dataExtensa(iso: string) { return `${semanaLonga(iso)}, ${diaMes(iso)}`; }
}
