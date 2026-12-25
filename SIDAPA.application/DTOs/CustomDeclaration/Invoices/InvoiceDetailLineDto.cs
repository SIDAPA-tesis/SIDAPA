namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="Number">Posición en la factura. No es el LN del layout, que puede tener huecos.</param>
/// <param name="LowConfidence">Solo los datos leídos con baja seguridad (HU-07), con su %; claves de InvoiceReadField.</param>
/// <param name="LayoutLineNumber">LN con el que se le unieron identificadores, permisos y series; vacío si no viene del layout.</param>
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
    IReadOnlyDictionary<string, decimal>? LowConfidence = null,
    int? LayoutLineNumber = null,
    IReadOnlyList<InvoiceLineIdentificadorDto>? Identificadores = null,
    IReadOnlyList<InvoiceLinePermitDto>? Permits = null,
    IReadOnlyList<InvoiceLineSeriesDto>? Series = null);
