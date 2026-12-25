namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record UpdateInvoiceLineDto(
    int DocumentId,
    int LineId,
    decimal Quantity,
    string UnitCode,
    decimal UnitPrice,
    string? Description,
    string? OriginCountryCode,
    decimal? WeightKg);
