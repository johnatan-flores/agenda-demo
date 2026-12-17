using System.Text.RegularExpressions;
using Agenda.Api.Data;
using Agenda.Api.Domain;
using Agenda.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agenda.Api.Endpoints;

public record NovoAgendamento(int ProfissionalId, int ServicoId, DateTime Inicio, string Nome, string Whatsapp);

public static partial class Publico
{
    [GeneratedRegex(@"\D")] private static partial Regex NaoDigito();

    public static void Mapear(WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/saude", () => Results.Ok(new { ok = true }));

        api.MapGet("/servicos", async (AgendaDb db) =>
            await db.Servicos.Where(s => s.Ativo).OrderBy(s => s.Categoria).ThenBy(s => s.Preco)
                .Select(s => new { s.Id, s.Categoria, s.Nome, s.Descricao, s.DuracaoMin, s.Preco }).ToListAsync());

        api.MapGet("/profissionais", async (int? servicoId, AgendaDb db) =>
        {
            var profs = await db.Profissionais.Where(p => p.Ativo).OrderBy(p => p.Id).ToListAsync();
            if (servicoId is int sid)
            {
                var s = await db.Servicos.FindAsync(sid);
                if (s is null) return Results.NotFound(new { erro = "Serviço não encontrado." });
                profs = profs.Where(p => p.Atende(s)).ToList();
            }
            return Results.Ok(profs.Select(p => new { p.Id, p.Nome, p.Especialidade, p.Cor }));
        });

        // Próximos dias em que o salão abre, com quantos horários livres cada um tem.
        api.MapGet("/dias", async (int profissionalId, int servicoId, AgendaDb db, Horarios horarios, Relogio relogio) =>
        {
            var (p, s, erro) = await Carregar(db, profissionalId, servicoId);
            if (erro is not null) return erro;
            var dias = new List<object>();
            for (var d = relogio.Hoje(); dias.Count < 12; d = d.AddDays(1))
            {
                if (!Funcionamento.AbreNo(d)) continue;
                var livres = await horarios.LivresAsync(p!, s!, d);
                dias.Add(new { data = d.ToString("yyyy-MM-dd"), livres = livres.Count });
            }
            return Results.Ok(dias);
        });

        api.MapGet("/horarios", async (int profissionalId, int servicoId, DateOnly data, AgendaDb db, Horarios horarios) =>
        {
            var (p, s, erro) = await Carregar(db, profissionalId, servicoId);
            if (erro is not null) return erro;
            var livres = await horarios.LivresAsync(p!, s!, data);
            return Results.Ok(livres.Select(h => h.ToString("HH:mm")));
        });

        api.MapPost("/agendamentos", async (NovoAgendamento req, AgendaDb db, Horarios horarios, Relogio relogio) =>
        {
            var nome = (req.Nome ?? "").Trim();
            var whats = NaoDigito().Replace(req.Whatsapp ?? "", "");
            if (whats.StartsWith("55") && whats.Length > 11) whats = whats[2..];
            var erros = new Dictionary<string, string[]>();
            if (nome.Length is < 2 or > 60) erros["nome"] = ["Informe seu nome (2 a 60 letras)."];
            if (whats.Length is < 10 or > 11) erros["whatsapp"] = ["Informe o WhatsApp com DDD, só números."];
            if (erros.Count > 0) return Results.ValidationProblem(erros, title: "Confira os dados");

            var (p, s, erro) = await Carregar(db, req.ProfissionalId, req.ServicoId);
            if (erro is not null) return erro;
            var inicio = DateTime.SpecifyKind(req.Inicio, DateTimeKind.Unspecified);

            // Isolamento serializável: dois clientes no mesmo horário não conseguem os dois reservar.
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                if (!await horarios.EstaLivreAsync(p!, s!, inicio))
                    return Results.Conflict(new { erro = "Esse horário acabou de ser ocupado. Escolha outro, por favor." });

                var codigo = Codigos.Novo();
                while (await db.Agendamentos.AnyAsync(a => a.Codigo == codigo)) codigo = Codigos.Novo();
                var ag = new Agendamento
                {
                    Codigo = codigo, ProfissionalId = p!.Id, ServicoId = s!.Id, Preco = s.Preco,
                    Inicio = inicio, Fim = inicio.AddMinutes(s.DuracaoMin), ClienteNome = nome,
                    ClienteWhatsapp = whats.Length == 11 ? $"{whats[..2]} {whats[2..7]}-{whats[7..]}" : $"{whats[..2]} {whats[2..6]}-{whats[6..]}",
                    CriadoEm = relogio.Agora(),
                };
                db.Agendamentos.Add(ag);
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return Results.Created($"/api/agendamentos/{ag.Codigo}", Resumo(ag, p, s));
            }
            catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException &&
                                       ex.GetBaseException() is PostgresException { SqlState: "40001" })
            {
                return Results.Conflict(new { erro = "Esse horário acabou de ser ocupado. Escolha outro, por favor." });
            }
        }).RequireRateLimiting("publico");

        api.MapGet("/agendamentos/{codigo}", async (string codigo, AgendaDb db) =>
        {
            var ag = await db.Agendamentos.Include(a => a.Profissional).Include(a => a.Servico)
                .FirstOrDefaultAsync(a => a.Codigo == codigo.ToUpper());
            return ag is null ? Results.NotFound(new { erro = "Agendamento não encontrado." }) : Results.Ok(Resumo(ag, ag.Profissional!, ag.Servico!));
        });
    }

    private static object Resumo(Agendamento a, Profissional p, Servico s) => new
    {
        a.Codigo, profissional = p.Nome, servico = s.Nome, a.Preco, s.DuracaoMin,
        inicio = a.Inicio.ToString("yyyy-MM-ddTHH:mm"), cliente = a.ClienteNome, status = a.Status.ToString(),
    };

    private static async Task<(Profissional?, Servico?, IResult?)> Carregar(AgendaDb db, int profissionalId, int servicoId)
    {
        var p = await db.Profissionais.FirstOrDefaultAsync(x => x.Id == profissionalId && x.Ativo);
        var s = await db.Servicos.FirstOrDefaultAsync(x => x.Id == servicoId && x.Ativo);
        if (p is null || s is null) return (null, null, Results.NotFound(new { erro = "Profissional ou serviço não encontrado." }));
        if (!p.Atende(s)) return (null, null, Results.BadRequest(new { erro = $"{p.Nome} não faz {s.Nome}." }));
        return (p, s, null);
    }
}
