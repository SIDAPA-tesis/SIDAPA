using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.DTOs.CaseFile.Expediente;

public record ExpedienteDetailDto(
    int Id,
    string ReferenciaNumber,
    string ClientName,
    string AduanaName,
    string OperationTypeName,
    ReferenciaStatusEnum Status,
    string StatusName,
    DateOnly? ArrivalDate,
    string? Notes,
    string? CapturadorName,
    DateTime CreatedAt,
    IReadOnlyList<ExpedienteDocumentDto> Documents,
    IReadOnlyList<RequiredDocumentDto> RequiredDocuments,
    IReadOnlyList<ExpedienteRequestDto> Requests);
