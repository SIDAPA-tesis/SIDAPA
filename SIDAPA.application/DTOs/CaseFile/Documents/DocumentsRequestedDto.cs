namespace SIDAPA.application.DTOs.CaseFile.Documents;

public record DocumentsRequestedDto(string ReferenciaNumber, IReadOnlyList<string> DocumentNames);
