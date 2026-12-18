namespace Refatoracao.Application;

public sealed record Pessoa(int Id, string Nome, string? Cargo);
public sealed record Comentario(long Id, string? Autor, string? Texto, string? CriadoEm);

public sealed record Piap(long Id, int? PlantaId, long? ReuniaoId, Pessoa? CriadoPor, string? Problema,
    string? Impacto, string? AcaoImediata, bool? Top3, bool? GoAndSee, bool? SuporteSolicitado,
    string? Status, string? CriadoEm, Etapa[] Escalonamentos, Comentario[] Comentarios)
{
    public int? CriadoPorId => CriadoPor?.Id;
}

public sealed record Etapa(long Id, string? NivelOrigem, string? NivelDestino,
    long? CampoEscalonadoId, string? Motivo, string? CriadoEm);

public sealed record Anterior(long Id, string? NivelOrigem, string? NivelDestino);
public sealed record ResumoPiap(string? Problema, string? Status, int? PlantaId);
public sealed record Escalonamento(long Id, long? PiapId, string? NivelOrigem, string? NivelDestino,
    long? CampoEscalonadoId, Anterior? EscalonamentoAnterior, string? Motivo, string? CriadoEm,
    ResumoPiap? PiapResumo);
