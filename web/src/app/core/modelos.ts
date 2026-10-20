// Formato dos dados que a API devolve.

export interface Convenio {
  id: string;
  nome: string;
  registroAns: string | null;
}

export interface PacienteResumo {
  id: string;
  nome: string;
  cpf: string; // mascarado
  dataNascimento: string; // yyyy-MM-dd
  telefone: string;
  convenio: string;
}

export interface PacienteDetalhe {
  id: string;
  nome: string;
  cpf: string;
  dataNascimento: string;
  telefone: string;
  email: string | null;
  convenioId: string;
  convenio: string;
  carteirinha: string | null;
  plano: string | null;
}

export type PacienteEntrada = Omit<PacienteDetalhe, 'id' | 'convenio'>;

export interface Profissional {
  id: string;
  nome: string;
  especialidade: string;
  registro: string;
  sala: string;
}

export interface Agendamento {
  id: string;
  inicio: string; // ISO com o fuso da clínica
  hora: string; // HH:mm
  pacienteId: string;
  paciente: string;
  convenio: string;
  profissionalId: string;
  profissional: string;
  status: StatusConsulta;
  observacao: string | null;
  chegouEm: string | null;
  chamadoEm: string | null;
}

export type StatusConsulta = 'Marcado' | 'Cancelado' | 'Chegou' | 'EmAtendimento' | 'Atendido';

/** Como cada status aparece na tela. */
export const NOMES_STATUS: Record<StatusConsulta, string> = {
  Marcado: 'Marcado',
  Cancelado: 'Cancelado',
  Chegou: 'Aguardando',
  EmAtendimento: 'Em atendimento',
  Atendido: 'Atendido',
};

/** Resposta ao finalizar um atendimento. numeroGuia é null quando o paciente é particular. */
export interface Finalizado {
  consulta: Agendamento;
  numeroGuia: number | null;
}

export interface Guia {
  id: string;
  numero: number;
  geradaEm: string;
  dataAtendimento: string;
  paciente: string;
  convenio: string;
  profissional: string;
  valor: number;
}

export interface Chamada {
  paciente: string;
  sala: string;
  profissional: string;
  hora: string;
}

export interface Painel {
  atual: Chamada | null;
  anteriores: Chamada[];
}

export interface Horario {
  inicio: string;
  hora: string;
  passou: boolean;
  agendamento: Agendamento | null;
}
