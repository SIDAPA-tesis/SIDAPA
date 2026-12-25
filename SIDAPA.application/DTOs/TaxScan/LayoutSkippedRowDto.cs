namespace SIDAPA.application.DTOs.TaxScan;

public record LayoutSkippedRowDto(string Sheet, int Row, string? InvoiceNumber, string? LineNumber, string Reason);
