namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="RowNumber">Fila como se ve en Excel.</param>
/// <param name="LineNumber">Lo que traía la columna LN; puede no ser un número.</param>
public record SkippedLayoutRowDto(string Sheet, int RowNumber, string? InvoiceNumber, string? LineNumber, string Reason);
