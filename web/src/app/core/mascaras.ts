/** Formata enquanto a pessoa digita. Guardamos o texto formatado; a API aceita com ou sem pontuação. */

const digitos = (texto: string, max: number) => texto.replace(/\D/g, '').slice(0, max);

export function mascaraCpf(texto: string): string {
  const d = digitos(texto, 11);
  return d
    .replace(/^(\d{3})(\d)/, '$1.$2')
    .replace(/^(\d{3})\.(\d{3})(\d)/, '$1.$2.$3')
    .replace(/\.(\d{3})(\d{1,2})$/, '.$1-$2');
}

export function mascaraTelefone(texto: string): string {
  const d = digitos(texto, 11);
  if (d.length <= 2) return d;
  if (d.length <= 6) return `(${d.slice(0, 2)}) ${d.slice(2)}`;
  const meio = d.length === 11 ? 7 : 6;
  return `(${d.slice(0, 2)}) ${d.slice(2, meio)}-${d.slice(meio)}`;
}
