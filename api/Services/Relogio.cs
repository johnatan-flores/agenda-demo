namespace Agenda.Api.Services;

/// <summary>Hora oficial do negócio (São Paulo). Todas as datas da agenda são guardadas nesse horário local.</summary>
public class Relogio
{
    private readonly TimeZoneInfo _fuso;

    public Relogio()
    {
        try { _fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException)
        {
            _fuso = TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "Brasília", "Brasília");
        }
    }

    public virtual DateTime Agora() =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _fuso), DateTimeKind.Unspecified);

    public DateOnly Hoje() => DateOnly.FromDateTime(Agora());
}

/// <summary>Regras de funcionamento da barbearia de demonstração.</summary>
public static class Funcionamento
{
    public static readonly TimeOnly Abre = new(9, 0);
    public static readonly TimeOnly Fecha = new(21, 0);
    public const int PassoMin = 30;
    public const int AntecedenciaMin = 30;
    public const int DiasAFrente = 30;

    /// <summary>Terça a sábado.</summary>
    public static bool AbreNo(DateOnly dia) => dia.DayOfWeek is >= DayOfWeek.Tuesday and <= DayOfWeek.Saturday;
}
