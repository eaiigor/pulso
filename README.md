# Pulso

Sistema de gestão para clínicas, do agendamento à guia TISS.

> Projeto pessoal, feito do zero, com dados 100% fictícios.

**Demo:** https://pulso.igorlima.dev. Na tela de login, é só clicar em **Recepção**, **Profissional** ou **Administração**.

O servidor da demo é gratuito e dorme quando ninguém usa. Se for o primeiro acesso em um tempo, a tela avisa e ele leva até um minuto para acordar.

![Tela inicial do Pulso, com a agenda de hoje e a fila de atendimento](docs/imagens/inicio.png)

## Por que eu fiz

Trabalho com sistemas de gestão para a área da saúde e quis ver como eu montaria um sozinho, do zero e em escala bem menor: só o caminho de uma consulta, da agenda até a guia do convênio. Tudo aqui foi escrito do zero com base em regras públicas, como o padrão TISS da ANS. Não tem código, telas nem dados de nenhuma empresa.

## Fluxo principal

Paciente agenda → chega e faz check-in → é chamado no painel → é atendido → a guia TISS é gerada.

## O que tem

- **Agenda** por profissional, com proteção contra horário duplo (inclusive duas pessoas marcando ao mesmo tempo)
- **Pacientes** com convênio e carteirinha, busca por nome ou CPF e CPF mascarado nas listas
- **Fila do dia** com check-in, tempo de espera e atualização em tempo real (SignalR)
- **Painel de chamada** para a TV da recepção, sem login, mostrando só o primeiro nome e a inicial do sobrenome (LGPD)
- **Atendimento**: anotação do profissional, que não pode ser alterada depois de finalizada
- **Guia de consulta TISS 4.03.00** em XML, validada contra os esquemas oficiais da ANS antes de ser gravada
- Perfis de acesso: recepção, profissional de saúde e administração

## Stack

| Parte | Ferramentas |
| --- | --- |
| Back-end | .NET 10, ASP.NET Core Minimal APIs, EF Core, ASP.NET Core Identity, SignalR |
| Banco | PostgreSQL |
| Front-end | Angular (standalone, signals, zoneless) |
| Testes | xUnit + Testcontainers (Postgres de verdade) |
| Ambiente | Docker Compose · GitHub Actions |

## Como rodar

Precisa de [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), [Node.js 24](https://nodejs.org) e [Docker Desktop](https://www.docker.com/products/docker-desktop) aberto.

```bash
# 1. Banco (o compose sobe só o Postgres)
docker compose up -d

# 2. API (http://localhost:5080)
cd api
dotnet run --project Pulso.Api

# 3. Front (http://localhost:4200), em outro terminal
cd web
npm install
npm start
```

No Windows, o `rodar.cmd` na raiz faz os três passos de uma vez e abre o navegador.

Na primeira subida a API cria o banco, três acessos de demonstração e alguns pacientes e consultas fictícios. O painel de chamada para a TV fica em http://localhost:4200/painel (sem login).

Na tela de login, é só clicar em **Recepção**, **Profissional** ou **Administração**.

### Testes

```bash
cd api
dotnet test
```

Os testes sobem um Postgres temporário em container, então o Docker precisa estar aberto.

## Estrutura

```text
pulso/
├── api/
│   ├── Pulso.Api/
│   │   ├── Acesso/        ← login e usuário logado
│   │   ├── Pacientes/     ← cadastro, busca e convênios
│   │   ├── Profissionais/ ← quem atende
│   │   ├── Agenda/        ← horários, marcar, remarcar e cancelar
│   │   ├── Atendimento/   ← check-in, fila do dia, painel de chamada e finalização
│   │   ├── Faturamento/   ← guia TISS, validação e esquemas oficiais da ANS (Tiss/)
│   │   ├── Shared/        ← banco, usuário, CPF, dados de demonstração, migrações
│   │   └── Program.cs
│   └── Pulso.Tests/
├── web/                   ← Angular
│   └── src/app/
│       ├── core/          ← login, tema, conexão com a API, avisos
│       ├── layout/        ← estrutura das telas internas e janelas
│       └── paginas/       ← uma pasta por tela (início, agenda, atendimento, pacientes, faturamento, painel)
└── docker-compose.yml
```

## Publicação (grátis)

| Parte | Onde | Configuração |
| --- | --- | --- |
| Banco | [Neon](https://neon.tech) (us-east-1) | Copiar a URL de conexão direta (sem pooling) |
| API | [Render](https://render.com) | `render.yaml` na raiz (New → Blueprint). Pede a URL do Neon na criação |
| Front | [Vercel](https://vercel.com) | Root Directory `web` (o `web/vercel.json` cuida do resto) |

A API aceita a URL do Neon direto (`postgresql://...`), cria as tabelas sozinha na primeira subida e grava as chaves de login no banco, para ninguém ser deslogado quando o servidor gratuito dorme. O endereço da API publicada fica em `web/src/environments/environment.prod.ts`, e os endereços do front liberados no CORS ficam em `Cors__Origens__*`, no Render.

## Padrão TISS

As guias seguem o Padrão TISS da ANS, versão 4.03.00 (Componente de Comunicação de novembro de 2025). Os esquemas XSD oficiais ficam em `api/Pulso.Api/Faturamento/Tiss` e vão junto com a aplicação. Toda guia é validada contra eles antes de ser gravada, e um teste automático garante isso a cada push.

## Autor

Igor Lima · [igorlima.dev](https://www.igorlima.dev)
