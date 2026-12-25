using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Liga a una de las facturas de un layout de Excel.</summary>
public record LigaFacturaViewModel(InvoiceKey Clave, string Numero, bool Confirmada, bool EsActual)
{
    public static LigaFacturaViewModel De(DocumentInvoiceDto factura, int documentoId, bool esActual) => new(
        new InvoiceKey(documentoId, factura.InvoiceId), factura.InvoiceNumber ?? FacturaLeidaViewModel.SinNumero,
        factura.IsConfirmed, esActual);
}
