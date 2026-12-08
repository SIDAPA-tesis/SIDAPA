namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record UnreadInvoiceDocumentDto(int DocumentId, int ReferenciaId, string FileName, string BucketPath);
