import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ApiService, mensagemDeErro } from '../core/api.service';
import { AuthService } from '../core/auth';
import { Agenda, AgendamentoAdmin, BloqueioAdmin, Profissional, Resumo, Servico, Status } from '../core/modelos';
import { diaMes, hora, isoDia, minutos, reais, semanaCurta, semanaLonga, somarDias } from '../core/datas';

const ALTURA_HORA = 72; // px por hora na grade do dia

@Component({
  selector: 'app-painel',
  imports: [FormsModule, RouterLink],
  templateUrl: './painel.component.html',
  styleUrl: './painel.component.css',
})
export class PainelComponent {
  private api = inject(ApiService);
  readonly auth = inject(AuthService);
  readonly reais = reais;
  readonly hora = hora;
  readonly diaMes = diaMes;
  readonly semanaCurta = semanaCurta;

  aba = signal<'agenda' | 'servicos'>('agenda');
  modo = signal<'dia' | 'semana'>('dia');
  hoje = isoDia(new Date());
  data = signal(this.hoje);
  agenda = signal<Agenda | null>(null);
  resumo = signal<Resumo | null>(null);
  erro = signal<string | null>(null);
  aviso = signal<string | null>(null);
  carregando = signal(false);

  selecionado = signal<AgendamentoAdmin | null>(null);
  bloqueioSel = signal<BloqueioAdmin | null>(null);
  novoBloqueio = signal<{ profissionalId: number; dia: string; inicio: string; fim: string; motivo: string } | null>(null);
  filtroProf = signal<number | 0>(0);

  servicos = signal<Servico[]>([]);
  editando = signal<Servico | null>(null);

  constructor() {
    this.carregar();
  }

  // ---------- carga ----------
  carregar() {
    this.carregando.set(true);
    this.erro.set(null);
    const dias = this.modo() === 'dia' ? 1 : 7;
    const inicio = this.data();
    forkJoin({ agenda: this.api.agenda(inicio, dias), resumo: this.api.resumo(this.data()) }).subscribe({
      next: ({ agenda, resumo }) => {
        this.agenda.set(agenda);
        this.resumo.set(resumo);
        this.carregando.set(false);
        const sel = this.selecionado();
        if (sel) this.selecionado.set(agenda.agendamentos.find((a) => a.id === sel.id) ?? null);
      },
      error: (e) => { this.erro.set(mensagemDeErro(e)); this.carregando.set(false); },
    });
  }

  mudarDia(n: number) {
    this.data.update((d) => somarDias(d, this.modo() === 'dia' ? n : n * 7));
    this.carregar();
  }
  irHoje() { this.data.set(this.hoje); this.carregar(); }
  escolherData(v: string) { if (v) { this.data.set(v); this.carregar(); } }
  trocarModo(m: 'dia' | 'semana') { this.modo.set(m); this.carregar(); }

  titulo = computed(() => {
    const a = this.agenda();
    if (this.modo() === 'dia') return `${semanaLonga(this.data())}, ${diaMes(this.data())}`;
    return a ? `${diaMes(a.de)} a ${diaMes(a.ate)}` : '';
  });
  fechado = computed(() => {
    const dow = new Date(this.data() + 'T12:00').getDay();
    return dow === 0 || dow === 1;
  });

  // ---------- grade do dia ----------
  horasGrade = computed(() => {
    const a = this.agenda();
    if (!a) return [];
    const ini = minutos(a.abre) / 60, fim = minutos(a.fecha) / 60;
    return Array.from({ length: fim - ini }, (_, i) => `${String(ini + i).padStart(2, '0')}:00`);
  });
  alturaGrade = computed(() => this.horasGrade().length * ALTURA_HORA);

  profissionaisVisiveis = computed(() => {
    const a = this.agenda();
    const f = this.filtroProf();
    return (a?.profissionais ?? []).filter((p) => !f || p.id === f);
  });

  doProfissional(p: Profissional) {
    return (this.agenda()?.agendamentos ?? []).filter((x) => x.profissionalId === p.id && x.inicio.startsWith(this.data()));
  }
  bloqueiosDo(p: Profissional) {
    return (this.agenda()?.bloqueios ?? []).filter((x) => x.profissionalId === p.id && x.inicio.startsWith(this.data()));
  }

  topo(inicio: string) {
    return ((minutos(inicio) - minutos(this.agenda()!.abre)) / 60) * ALTURA_HORA;
  }
  altura(inicio: string, fim: string) {
    return Math.max(((minutos(fim) - minutos(inicio)) / 60) * ALTURA_HORA - 4, 22);
  }

  linhaAgora = computed(() => {
    const a = this.agenda();
    if (!a || this.data() !== this.hoje || this.modo() !== 'dia') return null;
    const n = new Date();
    const m = n.getHours() * 60 + n.getMinutes();
    if (m < minutos(a.abre) || m > minutos(a.fecha)) return null;
    return ((m - minutos(a.abre)) / 60) * ALTURA_HORA;
  });

  // ---------- semana ----------
  diasSemana = computed(() => {
    const a = this.agenda();
    if (!a || this.modo() !== 'semana') return [];
    const f = this.filtroProf();
    return Array.from({ length: 7 }, (_, i) => somarDias(a.de, i)).map((d) => {
      const lista = a.agendamentos.filter((x) => x.inicio.startsWith(d) && (!f || x.profissionalId === f));
      const validos = lista.filter((x) => x.status !== 'Cancelado');
      return { data: d, lista, total: validos.length, valor: validos.reduce((s, x) => s + x.preco, 0) };
    });
  });

  prof(id: number) { return this.agenda()?.profissionais.find((p) => p.id === id); }

  // ---------- ações ----------
  abrir(a: AgendamentoAdmin) { this.bloqueioSel.set(null); this.novoBloqueio.set(null); this.selecionado.set(a); }
  fecharGaveta() { this.selecionado.set(null); this.bloqueioSel.set(null); this.novoBloqueio.set(null); }

  rotulo(s: Status) {
    return { Confirmado: 'Confirmado', Concluido: 'Atendido', Faltou: 'Faltou', Cancelado: 'Cancelado' }[s];
  }

  status(a: AgendamentoAdmin, s: Status) {
    this.api.mudarStatus(a.id, s).subscribe({
      next: () => { this.avisar(`Marcado como "${this.rotulo(s)}".`); this.carregar(); },
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }

  whatsLink(a: AgendamentoAdmin) {
    const n = '55' + a.whatsapp.replace(/\D/g, '');
    const txt = `Olá, ${a.cliente.split(' ')[0]}! Passando para lembrar do seu horário na navalha&flor: ${a.servico}, ${semanaLonga(a.inicio)} às ${hora(a.inicio)}. Até lá!`;
    return `https://wa.me/${n}?text=${encodeURIComponent(txt)}`;
  }

  abrirBloqueio(profissionalId?: number) {
    this.selecionado.set(null);
    this.bloqueioSel.set(null);
    this.novoBloqueio.set({
      profissionalId: profissionalId ?? this.agenda()?.profissionais[0]?.id ?? 1,
      dia: this.data(), inicio: '12:00', fim: '13:00', motivo: 'Almoço',
    });
  }

  salvarBloqueio() {
    const b = this.novoBloqueio();
    if (!b) return;
    this.api.bloquear({ profissionalId: +b.profissionalId, inicio: `${b.dia}T${b.inicio}`, fim: `${b.dia}T${b.fim}`, motivo: b.motivo }).subscribe({
      next: () => { this.novoBloqueio.set(null); this.avisar('Horário bloqueado.'); this.carregar(); },
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }

  removerBloqueio(b: BloqueioAdmin) {
    this.api.desbloquear(b.id).subscribe({
      next: () => { this.bloqueioSel.set(null); this.avisar('Bloqueio removido.'); this.carregar(); },
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }

  reiniciar() {
    if (this.carregando()) return;
    this.carregando.set(true);
    this.api.reiniciarDemo().subscribe({
      next: () => { this.fecharGaveta(); this.avisar('Demonstração reiniciada com dados novos.'); this.irHoje(); if (this.aba() === 'servicos') this.carregarServicos(); },
      error: (e) => { this.erro.set(mensagemDeErro(e)); this.carregando.set(false); },
    });
  }

  private avisar(t: string) {
    this.aviso.set(t);
    setTimeout(() => { if (this.aviso() === t) this.aviso.set(null); }, 3000);
  }

  // ---------- serviços ----------
  trocarAba(a: 'agenda' | 'servicos') {
    this.aba.set(a);
    this.fecharGaveta();
    if (a === 'servicos') this.carregarServicos();
  }
  carregarServicos() {
    this.api.servicosAdmin().subscribe({ next: (s) => this.servicos.set(s), error: (e) => this.erro.set(mensagemDeErro(e)) });
  }
  editar(s?: Servico) {
    this.editando.set(s ? { ...s } : { id: 0, categoria: 'Cabelo', nome: '', descricao: '', duracaoMin: 30, preco: 50, ativo: true });
  }
  salvarServico() {
    const s = this.editando();
    if (!s) return;
    this.api.salvarServico({ ...s, duracaoMin: +s.duracaoMin, preco: +s.preco }).subscribe({
      next: () => { this.editando.set(null); this.avisar('Serviço salvo. Já aparece no agendamento.'); this.carregarServicos(); },
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }
  alternarAtivo(s: Servico) {
    this.api.salvarServico({ ...s, ativo: !s.ativo }).subscribe({
      next: () => this.carregarServicos(),
      error: (e) => this.erro.set(mensagemDeErro(e)),
    });
  }
}
