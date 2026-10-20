/** Datas como texto "yyyy-MM-dd", o mesmo formato que a API usa. */

export function hojeTexto(): string {
  return paraTexto(new Date());
}

export function somarDias(data: string, dias: number): string {
  const [a, m, d] = data.split('-').map(Number);
  return paraTexto(new Date(a, m - 1, d + dias));
}

export function paraDate(data: string): Date {
  const [a, m, d] = data.split('-').map(Number);
  return new Date(a, m - 1, d);
}

function paraTexto(data: Date): string {
  const dois = (n: number) => String(n).padStart(2, '0');
  return `${data.getFullYear()}-${dois(data.getMonth() + 1)}-${dois(data.getDate())}`;
}

/** Idade em anos completos. */
export function idade(nascimento: string): number {
  const n = paraDate(nascimento);
  const hoje = new Date();
  let anos = hoje.getFullYear() - n.getFullYear();
  if (hoje.getMonth() < n.getMonth() || (hoje.getMonth() === n.getMonth() && hoje.getDate() < n.getDate())) anos--;
  return anos;
}
