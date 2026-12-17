using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Agenda.Api.Data;
using Agenda.Api.Domain;
using Agenda.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Agenda.Api.Endpoints;

public record Login(string Email, string Senha);
public record MudarStatus(StatusAgendamento Status);
public record NovoBloqueio(int ProfissionalId, DateTime Inicio, DateTime Fim, string Motivo);
public record DadosServico(string Categoria, string Nome, string Descricao, int DuracaoMin, decimal Preco, bool Ativo);

public static class Admin
{
    public static void Mapear(WebApplication app, IConfiguration cfg)
    {
        app.MapPost("/api/auth/login", (Login req, IConfiguration c) =>
        {
            var email = c["ADMIN_EMAIL"] ?? "";
            var senha = c["ADMIN_SENHA"] ?? "";
            if (!Igual(req.Email?.Trim().ToLowerInvariant() ?? "", email.ToLowerInvariant()) || !Igual(req.Senha ?? "", senha))
                return Results.Json(new { erro = "E-mail ou senha incorretos." }, statusCode: 401);

            var chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(c["JWT_KEY"]!));
            var token = new JwtSecurityToken(
                issuer: "agenda-demo", audience: "agenda-demo",
                claims: [new Claim(ClaimTypes.Name, email), new Claim(ClaimTypes.Role, "admin")],
                expires: DateTime.UtcNow.AddHours(8),
                signingCredentials: new SigningCredentials(chave, SecurityAlgorithms.HmacSha256));
            return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token), nome = "Recepção" });
        }).RequireRateLimiting("login");

        var adm = app.MapGroup("/api/admin").RequireAuthorization();

        adm.MapGet("/agenda", async (DateOnly? data, int? dias, AgendaDb db, Relogio relogio) =>
        {
            var ini = (data ?? relogio.Hoje()).ToDateTime(TimeOnly.MinValue);
            var fim = ini.AddDays(Math.Clamp(dias ?? 1, 1, 7));
            var profs = await db.Profissionais.Where(p => p.Ativo).OrderBy(p => p.Id)
                .Select(p => new { p.Id, p.Nome, p.Especialidade, p.Cor }).ToListAsync();
            var ags = await db.Agendamentos.Include(a => a.Servico)
                .Where(a => a.Inicio >= ini && a.Inicio < fim).OrderBy(a => a.Inicio)
                .Select(a => new
                {
                    a.Id, a.Codigo, a.ProfissionalId, servico = a.Servico!.Nome, a.Servico.Categoria, a.Preco,
                    inicio = a.Inicio, fim = a.Fim, cliente = a.ClienteNome, whatsapp = a.ClienteWhatsapp,
                    status = a.Status.ToString(),
                }).ToListAsync();
            var bls = await db.Bloqueios.Where(b => b.Inicio < fim && b.Fim > ini).OrderBy(b => b.Inicio)
                .Select(b => new { b.Id, b.ProfissionalId, b.Inicio, b.Fim, b.Motivo }).ToListAsync();
            return Results.Ok(new
            {
                de = DateOnly.FromDateTime(ini), ate = DateOnly.FromDateTime(fim.AddDays(-1)),
                abre = Funcionamento.Abre.ToString("HH:mm"), fecha = Funcionamento.Fecha.ToString("HH:mm"),
                profissionais = profs, agendamentos = ags.Select(a => new
                {
                    a.Id, a.Codigo, a.ProfissionalId, a.servico, a.Categoria, a.Preco,
                    inicio = a.inicio.ToString("yyyy-MM-ddTHH:mm"), fim = a.fim.ToString("yyyy-MM-ddTHH:mm"),
                    a.cliente, a.whatsapp, a.status,
                }),
                bloqueios = bls.Select(b => new
                {
                    b.Id, b.ProfissionalId, b.Motivo,
                    inicio = b.Inicio.ToString("yyyy-MM-ddTHH:mm"), fim = b.Fim.ToString("yyyy-MM-ddTHH:mm"),
                }),
            });
        });

        adm.MapPatch("/agendamentos/{id:int}/status", async (int id, MudarStatus req, AgendaDb db) =>
        {
            if (!Enum.IsDefined(req.Status)) return Results.BadRequest(new { erro = "Status inválido." });
            var ag = await db.Agendamentos.FindAsync(id);
            if (ag is null) return Results.NotFound(new { erro = "Agendamento não encontrado." });
            ag.Status = req.Status;
            await db.SaveChangesAsync();
            return Results.Ok(new { ag.Id, status = ag.Status.ToString() });
        });

        adm.MapPost("/bloqueios", async (NovoBloqueio req, AgendaDb db, Horarios horarios) =>
        {
            var ini = DateTime.SpecifyKind(req.Inicio, DateTimeKind.Unspecified);
            var fim = DateTime.SpecifyKind(req.Fim, DateTimeKind.Unspecified);
            var motivo = (req.Motivo ?? "").Trim();
            if (fim <= ini || (fim - ini).TotalHours > 12 || ini.Date != fim.AddTicks(-1).Date)
                return Results.BadRequest(new { erro = "O bloqueio precisa começar e terminar no mesmo dia (até 12 h)." });
            if (motivo.Length is < 2 or > 80) return Results.BadRequest(new { erro = "Informe o motivo (até 80 letras)." });
            if (!await db.Profissionais.AnyAsync(p => p.Id == req.ProfissionalId))
                return Results.NotFound(new { erro = "Profissional não encontrado." });

            var conflito = await db.Agendamentos.AnyAsync(a => a.ProfissionalId == req.ProfissionalId &&
                a.Status != StatusAgendamento.Cancelado && a.Inicio < fim && a.Fim > ini);
            if (conflito) return Results.Conflict(new { erro = "Já existe cliente marcado nesse intervalo. Remarque ou cancele antes de bloquear." });

            var b = new Bloqueio { ProfissionalId = req.ProfissionalId, Inicio = ini, Fim = fim, Motivo = motivo };
            db.Bloqueios.Add(b);
            await db.SaveChangesAsync();
            return Results.Created($"/api/admin/bloqueios/{b.Id}", new { b.Id });
        });

        adm.MapDelete("/bloqueios/{id:int}", async (int id, AgendaDb db) =>
        {
            var n = await db.Bloqueios.Where(b => b.Id == id).ExecuteDeleteAsync();
            return n == 0 ? Results.NotFound(new { erro = "Bloqueio não encontrado." }) : Results.NoContent();
        });

        adm.MapGet("/servicos", async (AgendaDb db) =>
            await db.Servicos.OrderBy(s => s.Categoria).ThenBy(s => s.Preco).ToListAsync());

        adm.MapPost("/servicos", async (DadosServico req, AgendaDb db) =>
        {
            var erro = Validar(req);
            if (erro is not null) return erro;
            var s = new Servico();
            Copiar(req, s);
            db.Servicos.Add(s);
            await db.SaveChangesAsync();
            return Results.Created($"/api/admin/servicos/{s.Id}", s);
        });

        adm.MapPut("/servicos/{id:int}", async (int id, DadosServico req, AgendaDb db) =>
        {
            var erro = Validar(req);
            if (erro is not null) return erro;
            var s = await db.Servicos.FindAsync(id);
            if (s is null) return Results.NotFound(new { erro = "Serviço não encontrado." });
            Copiar(req, s);
            await db.SaveChangesAsync();
            return Results.Ok(s);
        });

        adm.MapGet("/resumo", async (DateOnly? data, AgendaDb db, Relogio relogio) =>
        {
            var dia = data ?? relogio.Hoje();
            var ini = dia.ToDateTime(TimeOnly.MinValue);
            var doDia = await db.Agendamentos.Where(a => a.Inicio >= ini && a.Inicio < ini.AddDays(1))
                .Select(a => new { a.Status, a.Preco }).ToListAsync();
            var semana = await db.Agendamentos
                .Where(a => a.Inicio >= ini && a.Inicio < ini.AddDays(7) && a.Status != StatusAgendamento.Cancelado)
                .CountAsync();
            var validos = doDia.Where(a => a.Status != StatusAgendamento.Cancelado).ToList();
            return Results.Ok(new
            {
                data = dia,
                agendados = validos.Count,
                concluidos = doDia.Count(a => a.Status == StatusAgendamento.Concluido),
                faltas = doDia.Count(a => a.Status == StatusAgendamento.Faltou),
                cancelados = doDia.Count(a => a.Status == StatusAgendamento.Cancelado),
                previsto = validos.Where(a => a.Status != StatusAgendamento.Faltou).Sum(a => a.Preco),
                realizado = doDia.Where(a => a.Status == StatusAgendamento.Concluido).Sum(a => a.Preco),
                proximos7Dias = semana,
            });
        });

        app.MapPost("/api/admin/demo/reiniciar", async (DemoSeeder seeder) =>
        {
            await seeder.GarantirAsync(forcar: true);
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting("login");
    }

    private static IResult? Validar(DadosServico r)
    {
        if (string.IsNullOrWhiteSpace(r.Nome) || r.Nome.Length > 60) return Results.BadRequest(new { erro = "Nome do serviço: até 60 letras." });
        if (string.IsNullOrWhiteSpace(r.Categoria) || r.Categoria.Length > 40) return Results.BadRequest(new { erro = "Informe a categoria." });
        if (r.DuracaoMin is < 10 or > 240 || r.DuracaoMin % 10 != 0) return Results.BadRequest(new { erro = "Duração entre 10 e 240 minutos, de 10 em 10." });
        if (r.Preco is < 0 or > 10000) return Results.BadRequest(new { erro = "Preço inválido." });
        return null;
    }

    private static void Copiar(DadosServico r, Servico s)
    {
        s.Categoria = r.Categoria.Trim(); s.Nome = r.Nome.Trim(); s.Descricao = (r.Descricao ?? "").Trim();
        s.DuracaoMin = r.DuracaoMin; s.Preco = r.Preco; s.Ativo = r.Ativo;
    }

    private static bool Igual(string a, string b) =>
        b.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
