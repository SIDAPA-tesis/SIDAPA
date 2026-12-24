using System.Globalization;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

public record FacturaLeidaViewModel(InvoiceDocumentDto Documento, InvoiceDetailDto? Factura)
{
    public static FacturaLeidaViewModel Desde(ReadInvoiceDto dto) => new(dto.Document, dto.Invoice);

    public bool Coincide => Factura?.Difference == 0m;

    public static string Importe(decimal? valor) => valor?.ToString("N2", CultureInfo.InvariantCulture) ?? "No encontrado";
}
