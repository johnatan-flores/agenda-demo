const SEMANA = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb'];
const SEMANA_LONGA = ['domingo', 'segunda', 'terça', 'quarta', 'quinta', 'sexta', 'sábado'];
const MESES = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'];

/** Converte "yyyy-MM-dd" em Date local, sem efeito de fuso. */
export function paraData(iso: string): Date {
  const [a, m, d] = iso.slice(0, 10).split('-').map(Number);
  return new Date(a, m - 1, d);
}

export function isoDia(d: Date): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export function somarDias(iso: string, n: number): string {
  const d = paraData(iso);
  d.setDate(d.getDate() + n);
  return isoDia(d);
}

export const semanaCurta = (iso: string) => SEMANA[paraData(iso).getDay()];
export const semanaLonga = (iso: string) => SEMANA_LONGA[paraData(iso).getDay()];
export const diaMes = (iso: string) => `${paraData(iso).getDate()} ${MESES[paraData(iso).getMonth()]}`;
export const hora = (isoDataHora: string) => isoDataHora.slice(11, 16);

/** Minutos desde 00:00 de "yyyy-MM-ddTHH:mm" ou "HH:mm". */
export function minutos(v: string): number {
  const h = v.length > 5 ? v.slice(11, 16) : v;
  const [hh, mm] = h.split(':').map(Number);
  return hh * 60 + mm;
}

export const reais = (v: number) =>
  v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL', minimumFractionDigits: v % 1 ? 2 : 0 });
