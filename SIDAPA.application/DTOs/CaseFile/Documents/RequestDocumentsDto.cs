using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.DTOs.CaseFile.Documents;

/// <param name="UserId">El Capturador que pide; sale del token, nunca del formulario.</param>
/// <param name="Note">Una sola nota para todos los documentos que se piden.</param>
public record RequestDocumentsDto(int ReferenciaId, IReadOnlyList<DocumentTypeEnum> DocumentTypes, int UserId, string? Note = null);
