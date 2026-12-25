namespace SIDAPA.application.DTOs.TaxScan;

/// <param name="Row">Fila de la hoja Facturas, como se ve en Excel.</param>
/// <param name="BlankFields">
/// Celdas vacías, con los nombres de <see cref="LayoutField"/>. Un dato ilegible no está aquí: trae su aviso.
/// </param>
public record LayoutInvoiceDto(
    int Row,
    string InvoiceNumber,
    DateOnly? InvoiceDate,
    string? SupplierName,
    decimal? Total,
    decimal? Freight,
    decimal? Insurance,
    decimal? Packaging,
    decimal? OtherIncrementables,
    string? Incoterm,
    string? ValuationMethod,
    string? Currency,
    string? BillingCountry,
    IReadOnlyList<LayoutLineDto> Lines,
    IReadOnlyList<string> BlankFields,
    IReadOnlyList<string> Warnings);
