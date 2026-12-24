namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="Invoice">Vacía mientras el documento no se haya leído.</param>
public record ReadInvoiceDto(InvoiceDocumentDto Document, InvoiceDetailDto? Invoice);
