namespace Pulso.Api.Shared;

/// <summary>Validação e formatação de CPF. Guardamos só os 11 dígitos.</summary>
public static class Cpf
{
    public static string SoDigitos(string? cpf) => new((cpf ?? "").Where(char.IsDigit).ToArray());

    public static bool Valido(string? cpf)
    {
        var d = SoDigitos(cpf);
        if (d.Length != 11 || d.Distinct().Count() == 1)
            return false;

        return d[9] - '0' == Digito(d[..9]) && d[10] - '0' == Digito(d[..10]);
    }

    /// <summary>Calcula o dígito verificador para os dígitos informados (9 ou 10).</summary>
    public static int Digito(string digitos)
    {
        var peso = digitos.Length + 1;
        var soma = digitos.Sum(c => (c - '0') * peso--);
        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    public static string Formatar(string digitos) =>
        $"{digitos[..3]}.{digitos[3..6]}.{digitos[6..9]}-{digitos[9..]}";

    /// <summary>Mostra só o começo e os dígitos verificadores: 123.***.***-09.</summary>
    public static string Mascarar(string digitos) => $"{digitos[..3]}.***.***-{digitos[9..]}";
}
