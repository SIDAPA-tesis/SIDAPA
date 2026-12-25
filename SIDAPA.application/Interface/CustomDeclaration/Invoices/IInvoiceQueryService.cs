using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceQueryService
{
    /// <returns><c>null</c> si el documento no existe, no es una factura o no trae la factura pedida.</returns>
    Task<ReadInvoiceDto?> GetByDocumentAsync(InvoiceKey key, CancellationToken ct = default);

    Task<IReadOnlyList<InvoiceAccuracyItemDto>> GetAccuracyAsync(CancellationToken ct = default);
}
