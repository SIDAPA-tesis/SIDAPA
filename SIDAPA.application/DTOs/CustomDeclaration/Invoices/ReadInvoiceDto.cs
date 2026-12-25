namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="Invoice">Vacía mientras el documento no se haya leído.</param>
/// <param name="DocumentInvoices">Las facturas del documento, si trae más de una (layout de Excel).</param>
public record ReadInvoiceDto(
    InvoiceDocumentDto Document, InvoiceDetailDto? Invoice, IReadOnlyList<DocumentInvoiceDto>? DocumentInvoices = null);
