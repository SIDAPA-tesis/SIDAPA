namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record InvoiceDetailLineDto(
    int Number,
    string? PartNumber,
    string? Description,
    decimal? Quantity,
    string? UnitCode,
    decimal? UnitPrice,
    decimal? Amount,
    string? OriginCountryCode);
