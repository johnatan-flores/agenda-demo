using Agenda.Api.Data;
using Agenda.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Api.Services;

/// <summary>
/// Modo demonstração: cria a barbearia fictícia e, uma vez por dia, apaga tudo e gera uma agenda nova
/// para os próximos 7 dias. Assim quem visita sempre encontra um painel com movimento e horários livres.
/// </summary>
public class DemoSeeder(AgendaDb db, Relogio relogio, ILogger<DemoSeeder> log)
{
    private static readonly string[] Clientes =
    [
        "Bruno A.", "Carla M.", "Diego R.", "Elisa T.", "Fábio S.", "Gabi L.", "Henrique P.", "Isabela C.",
        "João V.", "Karen D.", "Lucas F.", "Marta N.", "Nicolas B.", "Olívia G.", "Paulo H.", "Renata O.",
        "Sérgio K.", "Tatiane E.", "Vinícius Q.", "Yara Z."
    ];

    public async Task GarantirAsync(bool forcar = false)
    {
        await db.Database.EnsureCreatedAsync();
        var hoje = relogio.Hoje().ToString("yyyy-MM-dd");
        var ultimo = await db.Configuracoes.FindAsync("demo:ultimo-reset");
        if (!forcar && ultimo?.Valor == hoje) return;

        log.LogInformation("Renovando os dados de demonstração ({Dia})", hoje);
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE \"Agendamentos\", \"Bloqueios\", \"Servicos\", \"Profissionais\" RESTART IDENTITY CASCADE");

        var servicos = new List<Servico>
        {
            new() { Categoria = "Cabelo", Nome = "Corte masculino", Descricao = "Tesoura ou máquina, com lavagem", DuracaoMin = 40, Preco = 60 },
            new() { Categoria = "Cabelo", Nome = "Corte feminino", Descricao = "Inclui escova modelada", DuracaoMin = 60, Preco = 110 },
            new() { Categoria = "Cabelo", Nome = "Coloração", Descricao = "Tinta e tonalizante, avaliação antes", DuracaoMin = 90, Preco = 180 },
            new() { Categoria = "Barba", Nome = "Barba completa", Descricao = "Toalha quente e navalha", DuracaoMin = 30, Preco = 45 },
            new() { Categoria = "Barba", Nome = "Corte + barba", Descricao = "O combo mais pedido", DuracaoMin = 60, Preco = 95 },
            new() { Categoria = "Barba", Nome = "Pigmentação", Descricao = "Preenchimento de falhas", DuracaoMin = 20, Preco = 50 },
            new() { Categoria = "Unhas", Nome = "Manicure", Descricao = "Cutilagem e esmaltação", DuracaoMin = 40, Preco = 40 },
            new() { Categoria = "Unhas", Nome = "Pedicure", Descricao = "Com hidratação", DuracaoMin = 50, Preco = 50 },
            new() { Categoria = "Unhas", Nome = "Esmaltação em gel", Descricao = "Dura até 3 semanas", DuracaoMin = 60, Preco = 90 },
        };
        var profissionais = new List<Profissional>
        {
            new() { Nome = "Diego", Especialidade = "Barbeiro · degradê e navalha", Categorias = "Barba,Corte masculino", Cor = "#E0894F" },
            new() { Nome = "Marina", Especialidade = "Cabeleireira · cortes e cor", Categorias = "Cabelo", Cor = "#4CC2B8" },
            new() { Nome = "Júlia", Especialidade = "Manicure · gel e nail art", Categorias = "Unhas", Cor = "#C9A0F0" },
        };
        db.Servicos.AddRange(servicos);
        db.Profissionais.AddRange(profissionais);
        await db.SaveChangesAsync();

        var agora = relogio.Agora();
        var rnd = new Random(relogio.Hoje().DayNumber);
        var ags = new List<Agendamento>();
        for (var d = 0; d < 7; d++)
        {
            var dia = relogio.Hoje().AddDays(d);
            if (!Funcionamento.AbreNo(dia)) continue;
            foreach (var p in profissionais)
            {
                var doProf = servicos.Where(p.Atende).ToList();
                var t = dia.ToDateTime(Funcionamento.Abre);
                var fecha = dia.ToDateTime(Funcionamento.Fecha);
                var ocupacao = d == 0 ? 0.4 : Math.Max(0.12, 0.34 - d * 0.04);
                while (t < fecha)
                {
                    var s = doProf[rnd.Next(doProf.Count)];
                    var fim = t.AddMinutes(s.DuracaoMin);
                    if (fim > fecha) break;
                    if (rnd.NextDouble() < ocupacao)
                    {
                        var status = StatusAgendamento.Confirmado;
                        if (fim <= agora) status = rnd.NextDouble() < 0.88 ? StatusAgendamento.Concluido : StatusAgendamento.Faltou;
                        else if (rnd.NextDouble() < 0.05) status = StatusAgendamento.Cancelado;
                        ags.Add(new Agendamento
                        {
                            Codigo = Codigos.Novo(rnd), ProfissionalId = p.Id, ServicoId = s.Id, Preco = s.Preco,
                            Inicio = t, Fim = fim, Status = status, CriadoEm = agora.AddDays(-rnd.Next(1, 6)),
                            ClienteNome = Clientes[rnd.Next(Clientes.Length)],
                            ClienteWhatsapp = $"11 9{rnd.Next(1000, 9999)}-{rnd.Next(1000, 9999)}",
                        });
                        t = fim.AddMinutes((Funcionamento.PassoMin - fim.Minute % Funcionamento.PassoMin) % Funcionamento.PassoMin);
                    }
                    else t = t.AddMinutes(Funcionamento.PassoMin);
                }
            }
        }
        db.Agendamentos.AddRange(ags);

        var amanha = relogio.Hoje().AddDays(1);
        while (!Funcionamento.AbreNo(amanha)) amanha = amanha.AddDays(1);
        db.Bloqueios.Add(new Bloqueio
        {
            ProfissionalId = profissionais[1].Id, Motivo = "Curso de colorimetria",
            Inicio = amanha.ToDateTime(new TimeOnly(14, 0)), Fim = amanha.ToDateTime(new TimeOnly(16, 0)),
        });

        if (ultimo is null) db.Configuracoes.Add(new Configuracao { Chave = "demo:ultimo-reset", Valor = hoje });
        else ultimo.Valor = hoje;
        await db.SaveChangesAsync();

        // O bloqueio não pode cruzar agendamentos que o sorteio colocou no mesmo horário.
        var bl = await db.Bloqueios.FirstAsync();
        var conflitos = db.Agendamentos.Where(a => a.ProfissionalId == bl.ProfissionalId && a.Inicio < bl.Fim && a.Fim > bl.Inicio);
        db.Agendamentos.RemoveRange(conflitos);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}

public static class Codigos
{
    private const string Letras = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public static string Novo(Random? rnd = null)
    {
        rnd ??= Random.Shared;
        return string.Concat(Enumerable.Range(0, 6).Select(_ => Letras[rnd.Next(Letras.Length)]));
    }
}

/// <summary>Confere uma vez por hora se o dia virou e, se virou, renova a demonstração.</summary>
public class DemoResetService(IServiceScopeFactory scopes, ILogger<DemoResetService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DemoSeeder>().GarantirAsync();
            }
            catch (Exception ex) { log.LogError(ex, "Falha ao renovar a demonstração"); }
            try { await Task.Delay(TimeSpan.FromHours(1), ct); } catch (TaskCanceledException) { }
        }
    }
}
