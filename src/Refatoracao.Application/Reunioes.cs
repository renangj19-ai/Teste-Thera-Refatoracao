namespace Refatoracao.Application;

public sealed record Planta(int Id, string Nome, string Codigo);

public sealed record Reuniao(long Id, int? PlantaId, Planta? Planta, string Nivel, DateOnly DataReuniao,
    string? DiaSemana, string? Inicio, string? Fim, string? Status, int? CampoTimerSegundos, string? ResumoTexto);

public sealed record ItemReuniao(long Id, int? PlantaId, string? PlantaNome, string Nivel, DateOnly DataReuniao,
    string? DiaSemana, string? Inicio, string? Fim, string? Status, int? CampoTimerSegundos, string? ResumoTexto,
    int TotalParticipantes, int TotalPresentes, int TotalPiaps, int TotalPlanosAbertos);

public sealed record Participante(int PessoaId, string Nome, string? Email, string? Cargo, bool? Presente, string? Papel);
public sealed record Pilar(int PilarId, string Descricao, int Ordem, int? TimerSegundos, string? Observacao);
public sealed record PlanoAcao(long Id, Pessoa? Dono, string? Descricao, DateOnly? Prazo, string? Status,
    string? Semaforo, bool? Concluido, Comentario[] Comentarios);

public sealed record Resumo(Reuniao Reuniao, Participante[] Participantes, Pilar[] Pilares,
    Indicador[] Indicadores, PlanoAcao[] PlanosAcao, Piap[] Piaps, Comentario[] Comentarios,
    long TempoMs, int ConsultasSql)
{
    public long TempoTotalPilaresSegundos => Pilares.Sum(p => (long)(p.TimerSegundos ?? 0));
}
