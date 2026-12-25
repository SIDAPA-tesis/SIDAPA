using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="LinesTotal">Vacío si algún renglón no tiene importe: la suma estaría incompleta.</param>
/// <param name="Difference">Entre la suma de los renglones y el total; vacía si no se pueden comparar.</param>
/// <param name="LowConfidence">Solo los datos leídos con baja seguridad (HU-07), con su %; claves de InvoiceReadField.</param>
/// <param name="MissingFields">Obligatorios vacíos que impiden confirmarla (SCRUM-80).</param>
public record InvoiceDetailDto(
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    string? CurrencyCode,
    string? IncotermCode,
    decimal? Total,
    string ReadSource,
    InvoiceDetailSupplierDto? Supplier,
    IReadOnlyList<InvoiceDetailLineDto> Lines,
    decimal? LinesTotal,
    decimal? Difference,
    IReadOnlyList<string> Warnings,
    IReadOnlyDictionary<string, decimal>? LowConfidence = null,
    bool IsConfirmed = false,
    IReadOnlyList<MissingInvoiceField>? MissingFields = null);
