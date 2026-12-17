using Agenda.Api.Data;
using Agenda.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Api.Services;

public record Intervalo(DateTime Inicio, DateTime Fim)
{
    public bool Cruza(DateTime ini, DateTime fim) => ini < Fim && fim > Inicio;
}

public class Horarios(AgendaDb db, Relogio relogio)
{
    /// <summary>Intervalos já ocupados do profissional no dia (agendamentos não cancelados e bloqueios).</summary>
    public async Task<List<Intervalo>> OcupadosAsync(int profissionalId, DateOnly dia, int? ignorarAgendamentoId = null)
    {
        var ini = dia.ToDateTime(TimeOnly.MinValue);
        var fim = ini.AddDays(1);
        var ags = await db.Agendamentos
            .Where(a => a.ProfissionalId == profissionalId && a.Status != StatusAgendamento.Cancelado
                        && a.Inicio < fim && a.Fim > ini && a.Id != (ignorarAgendamentoId ?? 0))
            .Select(a => new Intervalo(a.Inicio, a.Fim)).ToListAsync();
        var bls = await db.Bloqueios
            .Where(b => b.ProfissionalId == profissionalId && b.Inicio < fim && b.Fim > ini)
            .Select(b => new Intervalo(b.Inicio, b.Fim)).ToListAsync();
        return [.. ags, .. bls];
    }

    /// <summary>Horários de início livres para um serviço com um profissional num dia.</summary>
    public async Task<List<TimeOnly>> LivresAsync(Profissional prof, Servico servico, DateOnly dia)
    {
        var agora = relogio.Agora();
        if (!Funcionamento.AbreNo(dia) || dia < DateOnly.FromDateTime(agora) ||
            dia > DateOnly.FromDateTime(agora).AddDays(Funcionamento.DiasAFrente))
            return [];

        var ocupados = await OcupadosAsync(prof.Id, dia);
        var limite = agora.AddMinutes(Funcionamento.AntecedenciaMin);
        var livres = new List<TimeOnly>();
        var fechamento = dia.ToDateTime(Funcionamento.Fecha);
        for (var ini = dia.ToDateTime(Funcionamento.Abre); ini.AddMinutes(servico.DuracaoMin) <= fechamento; ini = ini.AddMinutes(Funcionamento.PassoMin))
        {
            var fim = ini.AddMinutes(servico.DuracaoMin);
            if (ini < limite) continue;
            if (ocupados.Any(o => o.Cruza(ini, fim))) continue;
            livres.Add(TimeOnly.FromDateTime(ini));
        }
        return livres;
    }

    /// <summary>Confere se um início exato é válido para o serviço (mesmas regras da lista de livres).</summary>
    public async Task<bool> EstaLivreAsync(Profissional prof, Servico servico, DateTime inicio)
    {
        if (inicio.Minute % Funcionamento.PassoMin != 0 || inicio.Second != 0) return false;
        var livres = await LivresAsync(prof, servico, DateOnly.FromDateTime(inicio));
        return livres.Contains(TimeOnly.FromDateTime(inicio));
    }
}
