using Agenda.Api.Data;
using Agenda.Api.Domain;
using Agenda.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Tests;

/// <summary>Relógio parado para os testes serem previsíveis.</summary>
class RelogioFixo(DateTime agora) : Relogio
{
    public override DateTime Agora() => agora;
}

public class HorariosTests
{
    // Quarta-feira, 16/12/2026, 08:00
    static readonly DateTime Agora = new(2026, 12, 16, 8, 0, 0);
    static readonly DateOnly Quinta = new(2026, 12, 17);

    static (AgendaDb db, Horarios h, Profissional p, Servico corte, Servico barba) Montar(DateTime? agora = null)
    {
        var db = new AgendaDb(new DbContextOptionsBuilder<AgendaDb>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var p = new Profissional { Nome = "Diego", Categorias = "Barba,Corte masculino" };
        var corte = new Servico { Categoria = "Cabelo", Nome = "Corte masculino", DuracaoMin = 40, Preco = 60 };
        var barba = new Servico { Categoria = "Barba", Nome = "Corte + barba", DuracaoMin = 60, Preco = 95 };
        db.AddRange(p, corte, barba);
        db.SaveChanges();
        return (db, new Horarios(db, new RelogioFixo(agora ?? Agora)), p, corte, barba);
    }

    [Fact]
    public async Task Dia_livre_tem_horarios_de_9h_ate_o_ultimo_que_cabe_antes_das_21h()
    {
        var (_, h, p, _, barba) = Montar();
        var livres = await h.LivresAsync(p, barba, Quinta);
        Assert.Equal(new TimeOnly(9, 0), livres.First());
        Assert.Equal(new TimeOnly(20, 0), livres.Last()); // 60 min: 20h termina às 21h
        Assert.Equal(23, livres.Count);
    }

    [Theory]
    [InlineData(2026, 12, 20)] // domingo
    [InlineData(2026, 12, 21)] // segunda
    [InlineData(2026, 12, 15)] // ontem
    public async Task Fechado_ou_passado_nao_tem_horarios(int a, int m, int d)
    {
        var (_, h, p, corte, _) = Montar();
        Assert.Empty(await h.LivresAsync(p, corte, new DateOnly(a, m, d)));
    }

    [Fact]
    public async Task Agendamento_ocupa_o_intervalo_inteiro_do_servico()
    {
        var (db, h, p, corte, barba) = Montar();
        db.Agendamentos.Add(new Agendamento { Codigo = "AAA111", ProfissionalId = p.Id, ServicoId = barba.Id,
            Inicio = Quinta.ToDateTime(new TimeOnly(10, 0)), Fim = Quinta.ToDateTime(new TimeOnly(11, 0)) });
        await db.SaveChangesAsync();

        var livres = await h.LivresAsync(p, corte, Quinta);
        Assert.DoesNotContain(new TimeOnly(9, 30), livres);  // 9:30 + 40 min invade as 10h
        Assert.DoesNotContain(new TimeOnly(10, 0), livres);
        Assert.DoesNotContain(new TimeOnly(10, 30), livres);
        Assert.Contains(new TimeOnly(9, 0), livres);         // 9:00–9:40 cabe
        Assert.Contains(new TimeOnly(11, 0), livres);
    }

    [Fact]
    public async Task Cancelado_libera_o_horario_e_bloqueio_ocupa()
    {
        var (db, h, p, corte, _) = Montar();
        db.Agendamentos.Add(new Agendamento { Codigo = "BBB222", ProfissionalId = p.Id, ServicoId = corte.Id, Status = StatusAgendamento.Cancelado,
            Inicio = Quinta.ToDateTime(new TimeOnly(10, 0)), Fim = Quinta.ToDateTime(new TimeOnly(10, 40)) });
        db.Bloqueios.Add(new Bloqueio { ProfissionalId = p.Id, Motivo = "Almoço",
            Inicio = Quinta.ToDateTime(new TimeOnly(12, 0)), Fim = Quinta.ToDateTime(new TimeOnly(13, 0)) });
        await db.SaveChangesAsync();

        var livres = await h.LivresAsync(p, corte, Quinta);
        Assert.Contains(new TimeOnly(10, 0), livres);
        Assert.DoesNotContain(new TimeOnly(12, 0), livres);
        Assert.DoesNotContain(new TimeOnly(11, 30), livres);
    }

    [Fact]
    public async Task Hoje_exige_30_minutos_de_antecedencia()
    {
        var (_, h, p, corte, _) = Montar(new DateTime(2026, 12, 17, 14, 10, 0));
        var livres = await h.LivresAsync(p, corte, Quinta);
        Assert.Equal(new TimeOnly(15, 0), livres.First()); // 14:30 fica a só 20 min
    }

    [Fact]
    public async Task Inicio_fora_da_grade_de_30_min_e_recusado()
    {
        var (_, h, p, corte, _) = Montar();
        Assert.False(await h.EstaLivreAsync(p, corte, Quinta.ToDateTime(new TimeOnly(10, 15))));
        Assert.True(await h.EstaLivreAsync(p, corte, Quinta.ToDateTime(new TimeOnly(10, 30))));
    }

    [Fact]
    public void Profissional_atende_por_categoria_ou_por_servico()
    {
        var p = new Profissional { Categorias = "Barba, Corte masculino" };
        Assert.True(p.Atende(new Servico { Categoria = "Barba", Nome = "Pigmentação" }));
        Assert.True(p.Atende(new Servico { Categoria = "Cabelo", Nome = "Corte masculino" }));
        Assert.False(p.Atende(new Servico { Categoria = "Cabelo", Nome = "Coloração" }));
    }
}
