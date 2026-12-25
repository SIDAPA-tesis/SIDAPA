namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="LowConfidence">Solo los datos leídos con baja seguridad (HU-07), con su %; claves de InvoiceReadField.</param>
public record InvoiceDetailLineDto(
    int Id,
    int Number,
    string? PartNumber,
    string? Description,
    decimal? Quantity,
    string? UnitCode,
    decimal? UnitPrice,
    decimal? Amount,
    string? OriginCountryCode,
    decimal? WeightKg = null,
    IReadOnlyDictionary<string, decimal>? LowConfidence = null);
