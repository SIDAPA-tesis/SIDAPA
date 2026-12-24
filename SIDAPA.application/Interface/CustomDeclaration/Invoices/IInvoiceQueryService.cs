using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceQueryService
{
    /// <returns><c>null</c> si el documento no existe o no es una factura.</returns>
    Task<ReadInvoiceDto?> GetByDocumentAsync(int documentId, CancellationToken ct = default);

    Task<IReadOnlyList<InvoiceAccuracyItemDto>> GetAccuracyAsync(CancellationToken ct = default);
}
