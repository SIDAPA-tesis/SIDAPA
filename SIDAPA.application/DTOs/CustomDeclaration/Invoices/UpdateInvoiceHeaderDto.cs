namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <summary>Datos generales como quedan después de corregirlos; un dato vacío se guarda vacío.</summary>
public record UpdateInvoiceHeaderDto(
    int DocumentId,
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    string? CurrencyCode,
    string? IncotermCode,
    decimal? Total);
