namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <summary>Lo que se cargó de un layout de Excel y lo que no (HU-08).</summary>
public record InvoiceLayoutLoadDto(
    InvoiceDocumentDto Document,
    IReadOnlyList<LoadedInvoiceDto> Invoices,
    IReadOnlyList<SkippedLayoutRowDto> SkippedRows)
{
    public int LineCount => Invoices.Sum(invoice => invoice.LineCount);
}
