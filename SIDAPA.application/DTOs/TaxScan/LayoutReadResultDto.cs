namespace SIDAPA.application.DTOs.TaxScan;

/// <summary>
/// Respuesta del lector (sidapa-reader) al leer el layout de Excel. Contrato: POST /layouts/read
/// </summary>
public record LayoutReadResultDto(
    IReadOnlyList<LayoutInvoiceDto> Invoices,
    IReadOnlyList<LayoutSkippedRowDto> SkippedRows,
    IReadOnlyList<string> Warnings);   // avisos de todo el archivo: falta una hoja o una columna opcional
