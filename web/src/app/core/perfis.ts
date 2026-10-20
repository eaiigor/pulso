/** Nome de cada perfil para mostrar na tela. */
export const NOMES_PERFIL: Record<string, string> = {
  admin: 'Administração',
  recepcao: 'Recepção',
  profissional: 'Profissional de saúde',
};

export function nomePerfil(perfis: string[] | undefined): string {
  return perfis?.map((p) => NOMES_PERFIL[p] ?? p).join(', ') ?? '';
}
