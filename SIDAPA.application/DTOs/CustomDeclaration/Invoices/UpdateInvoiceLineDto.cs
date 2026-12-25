namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record UpdateInvoiceLineDto(
    InvoiceKey Invoice,
    int LineId,
    decimal Quantity,
    string UnitCode,
    decimal UnitPrice,
    string? Description,
    string? OriginCountryCode,
    decimal? WeightKg);
