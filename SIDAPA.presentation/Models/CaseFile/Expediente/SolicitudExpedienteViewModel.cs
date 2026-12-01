using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.presentation.Models.CaseFile.Documents;

namespace SIDAPA.presentation.Models.CaseFile.Expediente;

/// <summary>Un envío de "Solicitar al cliente" (HU-04) en el historial de la referencia.</summary>
public record SolicitudExpedienteViewModel(
    string PidioNombre, DateTime Pedida, string? Nota, IReadOnlyList<DocumentoSolicitadoViewModel> Documentos)
{
    public int Entregados => Documentos.Count(d => d.Entregado is not null);
    public bool Completa => Entregados == Documentos.Count;
    public string Color => Completa ? "success" : "warning";

    public string Estado => Completa ? "Entregada"
        : Entregados == 0 ? "Pendiente"
        : $"{Entregados} de {Documentos.Count} entregados";

    public string Resumen => Documentos.Count == 1 ? "1 documento" : $"{Documentos.Count} documentos";

    // ope_solicitud_documento guarda una fila por documento. Un clic las crea todas en la misma transacción con el
    // mismo usuario, la misma hora y la misma nota (DocumentRequestService.RequestAsync): con eso se rearma el envío.
    public static IReadOnlyList<SolicitudExpedienteViewModel> Agrupar(
        IEnumerable<ExpedienteRequestDto> filas, TimeZoneInfo zonaHoraria) => filas
        .GroupBy(f => (f.RequestedAt, f.RequestedByName, f.Note))
        .OrderByDescending(g => g.Key.RequestedAt)
        .Select(g => new SolicitudExpedienteViewModel(
            g.Key.RequestedByName,
            SolicitudesPendientesViewModel.HoraLocal(g.Key.RequestedAt, zonaHoraria),
            g.Key.Note,
            g.Select(f => new DocumentoSolicitadoViewModel(
                    f.TypeName,
                    f.AttendedAt is { } entregado ? SolicitudesPendientesViewModel.HoraLocal(entregado, zonaHoraria) : null))
                .ToList()))
        .ToList();
}
