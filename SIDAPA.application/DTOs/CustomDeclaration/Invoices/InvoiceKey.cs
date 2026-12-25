namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <summary>
/// Una factura dentro de su documento. Un XML o PDF trae una sola y basta el documento; el layout de Excel trae varias:
/// sin <paramref name="InvoiceId"/> es la primera.
/// </summary>
public readonly record struct InvoiceKey(int DocumentId, int? InvoiceId = null)
{
    public static implicit operator InvoiceKey(int documentId) => new(documentId);
}
