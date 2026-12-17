namespace Agenda.Api.Domain;

public enum StatusAgendamento { Confirmado = 0, Concluido = 1, Faltou = 2, Cancelado = 3 }

public class Profissional
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Especialidade { get; set; } = "";
    /// <summary>O que atende, separado por vírgula: categorias inteiras ("Barba") ou serviços específicos ("Corte masculino").</summary>
    public string Categorias { get; set; } = "";
    public string Cor { get; set; } = "#E0894F";
    public bool Ativo { get; set; } = true;

    public bool Atende(Servico s) =>
        Categorias.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                  .Any(x => x.Equals(s.Categoria, StringComparison.OrdinalIgnoreCase) || x.Equals(s.Nome, StringComparison.OrdinalIgnoreCase));
}

public class Servico
{
    public int Id { get; set; }
    public string Categoria { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Descricao { get; set; } = "";
    public int DuracaoMin { get; set; }
    public decimal Preco { get; set; }
    public bool Ativo { get; set; } = true;
}

public class Agendamento
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public int ProfissionalId { get; set; }
    public Profissional? Profissional { get; set; }
    public int ServicoId { get; set; }
    public Servico? Servico { get; set; }
    /// <summary>Horário local de São Paulo, sem fuso (timestamp without time zone).</summary>
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public string ClienteNome { get; set; } = "";
    public string ClienteWhatsapp { get; set; } = "";
    public decimal Preco { get; set; }
    public StatusAgendamento Status { get; set; } = StatusAgendamento.Confirmado;
    public DateTime CriadoEm { get; set; }
}

public class Bloqueio
{
    public int Id { get; set; }
    public int ProfissionalId { get; set; }
    public Profissional? Profissional { get; set; }
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public string Motivo { get; set; } = "";
}

public class Configuracao
{
    public string Chave { get; set; } = "";
    public string Valor { get; set; } = "";
}
