using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceRepository
{
    Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetUnreadInvoiceDocumentsAsync(CancellationToken ct = default);
    Task<int?> FindSupplierIdByTaxIdAsync(string taxId, CancellationToken ct = default);
    Task<CatalogCodesDto> FilterActiveCodesAsync(CatalogCodesDto codes, CancellationToken ct = default);
    Task AddAsync(InvoiceEntity invoice, CancellationToken ct = default);
}
