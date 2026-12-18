# navalha&flor · Agendamento online com painel

Sistema de agendamento para barbearia e salão: o cliente escolhe serviço, profissional, dia e horário livre e confirma pelo WhatsApp; a recepção acompanha tudo num painel com agenda, status e faturamento do dia.

> A primeira visita pode levar até 1 minuto para abrir (plano gratuito do Render "acorda" o serviço).

> **Projeto de demonstração da [JF Studio](https://johnatanflores.com.br/jf-studio/).** A barbearia e todos os dados são fictícios e voltam ao padrão todo dia.

**Demo:** https://agenda-navalha-flor.onrender.com · **Painel:** https://agenda-navalha-flor.onrender.com/painel · login `demo@jfstudio.com.br` / `demo1234`

## Veja funcionando

<table>
<tr>
<td width="34%" valign="top"><b>O cliente marca pelo celular</b><br><img src="docs/agendamento-celular.gif" alt="Cliente escolhe Corte + barba, o horário das 15:30 com o Diego, informa nome e WhatsApp e recebe a confirmação" width="100%"></td>
<td valign="top"><b>O horário aparece no painel da recepção</b><br><img src="docs/painel-recepcao.gif" alt="Painel da recepção: a agenda do dia mostra o horário do Rafael, que é marcado como atendido; depois a visão da semana e os serviços" width="100%"></td>
</tr>
</table>

Prefere em vídeo? [agendamento no celular (MP4)](docs/agendamento-celular.mp4) · [painel da recepção (MP4)](docs/painel-recepcao.mp4)

## Telas

**Agendamento online**

<img src="docs/01-agendamento.webp" alt="Página de agendamento no computador, com etapas e resumo ao lado" width="100%">

<table>
<tr>
<td align="center"><img src="docs/02-horarios-celular.webp" alt="Dias e horários livres por turno" width="240"><br>Só horários livres</td>
<td align="center"><img src="docs/03-dados-celular.webp" alt="Nome e WhatsApp do cliente" width="240"><br>Dados do cliente</td>
<td align="center"><img src="docs/04-confirmado-celular.webp" alt="Confirmação com código e botão do WhatsApp" width="240"><br>Horário garantido</td>
</tr>
</table>

**Painel da recepção**

<img src="docs/05-painel-dia.webp" alt="Agenda do dia em colunas por profissional, com resumo de agendados e faturamento" width="100%">

<table>
<tr>
<td><img src="docs/06-painel-detalhe.webp" alt="Detalhe do agendamento com status e lembrete no WhatsApp" width="100%"><br>Status e lembrete no WhatsApp</td>
<td><img src="docs/07-painel-semana.webp" alt="Visão dos próximos 7 dias" width="100%"><br>Visão da semana</td>
</tr>
<tr>
<td colspan="2"><img src="docs/08-painel-servicos.webp" alt="Cadastro de serviços e preços" width="100%"><br>Serviços e preços</td>
</tr>
</table>

## O que ele faz

**Para o cliente**
- Agendamento em 4 passos: serviço → profissional → dia → horário
- Só mostra horários que realmente cabem: respeita a duração do serviço, outros clientes, bloqueios e o horário de funcionamento (ter a sáb, 9h às 21h)
- Dois clientes no mesmo horário? Só um consegue (transação serializável no PostgreSQL)
- Confirmação com código e botão para enviar o resumo no WhatsApp

**Para a recepção (painel)**
- Agenda do dia em colunas por profissional, com linha de "agora"
- Visão de 7 dias com total de clientes e valor por dia
- Marcar como atendido, faltou ou cancelado (cancelar libera o horário na hora)
- Lembrete pronto para o cliente no WhatsApp
- Bloqueio de horário (almoço, folga, curso)
- Cadastro de serviços e preços, com efeito imediato no site
- Resumo do dia: agendados, atendidos, faltas, previsto e já recebido

## Tecnologias

| Camada | Uso |
|---|---|
| Front-end | Angular 19 (standalone, signals, lazy loading) |
| API | .NET 8 Minimal API, EF Core, JWT, rate limiting |
| Banco | PostgreSQL (Neon) |
| Deploy | Docker multi-stage, um único serviço no Render |
| Qualidade | xUnit (regras de horário) + GitHub Actions |

```
agenda-demo/
├─ api/      API .NET (serve também o Angular compilado em wwwroot)
├─ web/      Front-end Angular
├─ tests/    Testes das regras de agenda
├─ Dockerfile
└─ render.yaml
```

## Rodando localmente

Pré-requisitos: .NET 8 SDK, Node 22 e um PostgreSQL. Sem permissão para instalar o Postgres na máquina, crie um branch `dev` gratuito na Neon e use a string de conexão dele.

```powershell
# 1. Variáveis (só nesta janela do terminal; nada fica salvo no código)
$env:DATABASE_URL = "postgresql://usuario:senha@host/banco?sslmode=require"
$env:JWT_KEY      = [Convert]::ToBase64String((1..48 | % { Get-Random -Max 256 }))
$env:ADMIN_EMAIL  = "demo@jfstudio.com.br"
$env:ADMIN_SENHA  = "demo1234"

# 2. API (cria as tabelas e os dados fictícios na primeira vez)
cd api
dotnet run --urls http://localhost:5080

# 3. Em outro terminal: front com recarga automática
cd web
npm install
npx ng serve      # http://localhost:4200 (o /api vai para a porta 5080)
```

Testes: `dotnet test` na raiz.

## Deploy (Render + Neon)

1. Na Neon, crie o banco e copie a connection string.
2. No Render: **New → Blueprint** e aponte para este repositório (ele lê o `render.yaml`).
3. Cole a connection string em `DATABASE_URL`. O `JWT_KEY` é gerado pelo próprio Render.

## Segurança

- Nenhum segredo no código: tudo vem de variáveis de ambiente (`.env` está no `.gitignore`).
- Painel protegido por JWT; login e agendamento com limite de tentativas por IP.
- Validação no servidor de nome, WhatsApp, horário e serviço.
- Site marcado como `noindex`, por ser demonstração.

## Licença

Código para portfólio. Marca, textos e dados da navalha&flor são fictícios.
