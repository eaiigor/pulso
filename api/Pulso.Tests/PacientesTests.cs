using System.Net;
using System.Net.Http.Json;
using Pulso.Api.Pacientes;

namespace Pulso.Tests;

public class PacientesTests(PulsoApiFactory api) : IClassFixture<PulsoApiFactory>
{
    [Fact]
    public async Task Recepcao_cadastra_paciente_e_encontra_pelo_nome()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var convenio = await PrimeiroConvenio(cliente);

        var criado = await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Otávio Teixeira", "39053344705", convenio));
        var lista = await cliente.GetFromJsonAsync<List<PacienteResumo>>("/pacientes?busca=otávio");

        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var achado = Assert.Single(lista!);
        Assert.Equal("Otávio Teixeira", achado.Nome);
        Assert.Equal("390.***.***-05", achado.Cpf);   // na lista o CPF vem mascarado
    }

    [Fact]
    public async Task Busca_por_cpf_funciona_com_ou_sem_pontuacao()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var convenio = await PrimeiroConvenio(cliente);
        await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Priscila Nunes", "11144477735", convenio));

        var semPontos = await cliente.GetFromJsonAsync<List<PacienteResumo>>("/pacientes?busca=111444");
        var comPontos = await cliente.GetFromJsonAsync<List<PacienteResumo>>("/pacientes?busca=111.444");

        Assert.Contains(semPontos!, p => p.Nome == "Priscila Nunes");
        Assert.Contains(comPontos!, p => p.Nome == "Priscila Nunes");
    }

    [Fact]
    public async Task Cpf_invalido_e_recusado()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var convenio = await PrimeiroConvenio(cliente);

        var resposta = await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Teste Inválido", "12345678900", convenio));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("CPF inválido", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cpf_repetido_e_recusado()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var convenio = await PrimeiroConvenio(cliente);
        await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Primeiro", "86288366757", convenio));

        var repetido = await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Segundo", "862.883.667-57", convenio));

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
    }

    [Fact]
    public async Task Edicao_atualiza_os_dados()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var convenio = await PrimeiroConvenio(cliente);
        var criado = await (await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Rafael Dias", "24681357928", convenio)))
            .Content.ReadFromJsonAsync<PacienteDetalhe>();

        var editado = NovoPaciente("Rafael Dias Moreira", "24681357928", convenio) with { Telefone = "11 91234-5678" };
        var resposta = await cliente.PutAsJsonAsync($"/pacientes/{criado!.Id}", editado);
        var aberto = await cliente.GetFromJsonAsync<PacienteDetalhe>($"/pacientes/{criado.Id}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Rafael Dias Moreira", aberto!.Nome);
        Assert.Equal("246.813.579-28", aberto.Cpf);   // aberto para edição, o CPF vem completo
    }

    [Fact]
    public async Task Profissional_ve_pacientes_mas_nao_cadastra()
    {
        var cliente = await api.ClienteLogadoAsync("medico@pulso.demo");
        var convenio = await PrimeiroConvenio(cliente);

        var lista = await cliente.GetAsync("/pacientes");
        var cadastro = await cliente.PostAsJsonAsync("/pacientes", NovoPaciente("Não Pode", "46027587466", convenio));

        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cadastro.StatusCode);
    }

    private static async Task<Guid> PrimeiroConvenio(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<List<ConvenioDto>>("/convenios"))!.First().Id;

    private static PacienteEntrada NovoPaciente(string nome, string cpf, Guid convenioId) =>
        new(nome, cpf, new DateOnly(1990, 6, 15), "(11) 98888-7777", null, convenioId, null, null);
}
