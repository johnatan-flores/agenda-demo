export interface Servico {
  id: number;
  categoria: string;
  nome: string;
  descricao: string;
  duracaoMin: number;
  preco: number;
  ativo?: boolean;
}

export interface Profissional {
  id: number;
  nome: string;
  especialidade: string;
  cor: string;
}

export interface Dia {
  data: string; // yyyy-MM-dd
  livres: number;
}

export interface Confirmacao {
  codigo: string;
  profissional: string;
  servico: string;
  preco: number;
  duracaoMin: number;
  inicio: string; // yyyy-MM-ddTHH:mm
  cliente: string;
  status: string;
}

export type Status = 'Confirmado' | 'Concluido' | 'Faltou' | 'Cancelado';

export interface AgendamentoAdmin {
  id: number;
  codigo: string;
  profissionalId: number;
  servico: string;
  categoria: string;
  preco: number;
  inicio: string;
  fim: string;
  cliente: string;
  whatsapp: string;
  status: Status;
}

export interface BloqueioAdmin {
  id: number;
  profissionalId: number;
  motivo: string;
  inicio: string;
  fim: string;
}

export interface Agenda {
  de: string;
  ate: string;
  abre: string;
  fecha: string;
  profissionais: Profissional[];
  agendamentos: AgendamentoAdmin[];
  bloqueios: BloqueioAdmin[];
}

export interface Resumo {
  data: string;
  agendados: number;
  concluidos: number;
  faltas: number;
  cancelados: number;
  previsto: number;
  realizado: number;
  proximos7Dias: number;
}
