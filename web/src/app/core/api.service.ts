import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import {
  Agenda, AgendamentoAdmin, Confirmacao, Dia, Profissional, Resumo, Servico, Status,
} from './modelos';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);

  // Público
  servicos() { return this.http.get<Servico[]>('/api/servicos'); }
  profissionais(servicoId: number) {
    return this.http.get<Profissional[]>('/api/profissionais', { params: { servicoId } });
  }
  dias(profissionalId: number, servicoId: number) {
    return this.http.get<Dia[]>('/api/dias', { params: { profissionalId, servicoId } });
  }
  horarios(profissionalId: number, servicoId: number, data: string) {
    return this.http.get<string[]>('/api/horarios', { params: { profissionalId, servicoId, data } });
  }
  agendar(dados: { profissionalId: number; servicoId: number; inicio: string; nome: string; whatsapp: string }) {
    return this.http.post<Confirmacao>('/api/agendamentos', dados);
  }

  // Painel
  login(email: string, senha: string) {
    return this.http.post<{ token: string; nome: string }>('/api/auth/login', { email, senha });
  }
  agenda(data: string, dias = 1) {
    return this.http.get<Agenda>('/api/admin/agenda', { params: new HttpParams().set('data', data).set('dias', dias) });
  }
  resumo(data: string) { return this.http.get<Resumo>('/api/admin/resumo', { params: { data } }); }
  mudarStatus(id: number, status: Status) {
    return this.http.patch<Pick<AgendamentoAdmin, 'id' | 'status'>>(`/api/admin/agendamentos/${id}/status`, { status });
  }
  bloquear(b: { profissionalId: number; inicio: string; fim: string; motivo: string }) {
    return this.http.post<{ id: number }>('/api/admin/bloqueios', b);
  }
  desbloquear(id: number) { return this.http.delete<void>(`/api/admin/bloqueios/${id}`); }
  servicosAdmin() { return this.http.get<Servico[]>('/api/admin/servicos'); }
  salvarServico(s: Servico) {
    const { id, ...dados } = s;
    return id ? this.http.put<Servico>(`/api/admin/servicos/${id}`, dados) : this.http.post<Servico>('/api/admin/servicos', dados);
  }
  reiniciarDemo() { return this.http.post<void>('/api/admin/demo/reiniciar', {}); }
}

/** Mensagem amigável a partir de um erro HTTP da API. */
export function mensagemDeErro(e: any): string {
  if (e?.status === 0) return 'Sem conexão com o servidor. Tente de novo em instantes.';
  if (e?.status === 429) return 'Muitas tentativas seguidas. Aguarde alguns minutos.';
  const corpo = e?.error;
  if (corpo?.erro) return corpo.erro;
  if (corpo?.errors) return Object.values(corpo.errors).flat().join(' ');
  return 'Algo deu errado. Tente de novo.';
}
