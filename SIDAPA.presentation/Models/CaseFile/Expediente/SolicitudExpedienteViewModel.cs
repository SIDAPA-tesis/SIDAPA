using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.presentation.Models.CaseFile.Documents;

namespace SIDAPA.presentation.Models.CaseFile.Expediente;

public record SolicitudExpedienteViewModel(string Documento, string? Nota, string PidioNombre, DateTime Pedida, DateTime? Entregada)
{
    public static SolicitudExpedienteViewModel Desde(ExpedienteRequestDto solicitud, TimeZoneInfo zonaHoraria) => new(
        solicitud.TypeName,
        solicitud.Note,
        solicitud.RequestedByName,
        SolicitudesPendientesViewModel.HoraLocal(solicitud.RequestedAt, zonaHoraria),
        solicitud.AttendedAt is { } entregada ? SolicitudesPendientesViewModel.HoraLocal(entregada, zonaHoraria) : null);
}
