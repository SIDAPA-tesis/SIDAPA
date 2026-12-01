using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CaseFile;

namespace SIDAPA.application.DTOs.CaseFile.Expediente;

/// <param name="DocumentId">El archivo que decide <paramref name="Status"/>; null si no llegó ninguno de ese tipo.</param>
public record ChecklistItemDto(DocumentTypeEnum Type, string Name, bool IsMandatory, DocumentStatusEnum Status, int? DocumentId = null)
{
    public bool CanBeRequested => DocumentRequestRule.CanBeRequested(Status);
}
