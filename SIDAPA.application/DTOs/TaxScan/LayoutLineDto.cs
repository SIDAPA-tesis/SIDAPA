namespace SIDAPA.application.DTOs.TaxScan;

public record LayoutLineDto(
    int LineNumber,
    string? PartNumber,
    string? Fraccion,               // 8 dígitos, o 10 con el NICO
    string? Description,
    string? DescriptionEs,
    string? OriginCountry,
    bool? AppliesTradeAgreement,
    string? Unit,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? WeightKg,
    decimal? Amount,
    IReadOnlyList<LayoutIdentificadorDto> Identificadores,
    IReadOnlyList<LayoutPermitDto> Permits,
    IReadOnlyList<LayoutSeriesDto> Series);
