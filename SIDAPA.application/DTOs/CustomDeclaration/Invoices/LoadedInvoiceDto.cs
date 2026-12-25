namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="LinesTotal">Vacío si a algún renglón le falta el importe.</param>
public record LoadedInvoiceDto(
    int InvoiceId,
    string? InvoiceNumber,
    int LineCount,
    string? CurrencyCode,
    decimal? Total,
    decimal? LinesTotal,
    IReadOnlyList<string> Warnings,
    bool IsConfirmed,
    int IdentificadorCount = 0,
    int PermitCount = 0,
    int SeriesCount = 0);
