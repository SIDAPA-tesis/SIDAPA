using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.DTOs.CaseFile.Expediente;

/// <summary>Una fila de ope_solicitud_documento: qué se le pidió al cliente, quién y cuándo (HU-04).</summary>
public record ExpedienteRequestDto(
    int Id,
    DocumentTypeEnum Type,
    string TypeName,
    string? Note,
    string RequestedByName,
    DateTime RequestedAt,
    DateTime? AttendedAt);
