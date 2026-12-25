namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record DocumentInvoiceDto(int InvoiceId, string? InvoiceNumber, bool IsConfirmed);
