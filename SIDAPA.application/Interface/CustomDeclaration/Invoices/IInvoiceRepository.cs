using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceRepository
{
    Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetUnreadInvoiceDocumentsAsync(CancellationToken ct = default);
    Task<int?> FindSupplierIdByTaxIdAsync(string taxId, CancellationToken ct = default);
    Task<CatalogCodesDto> FilterActiveCodesAsync(CatalogCodesDto codes, CancellationToken ct = default);
    Task AddAsync(InvoiceEntity invoice, CancellationToken ct = default);

    /// <returns><c>null</c> si el documento no existe o no es de tipo factura.</returns>
    Task<InvoiceDocumentDto?> GetInvoiceDocumentAsync(int documentId, CancellationToken ct = default);
    Task<InvoiceEntity?> GetByDocumentIdAsync(int documentId, CancellationToken ct = default);

    /// <summary>Por nombre de archivo; si el mismo archivo se subió varias veces, la última lectura.</summary>
    Task<IReadOnlyDictionary<string, InvoiceEntity>> GetLatestByFileNamesAsync(
        IReadOnlyCollection<string> fileNames, CancellationToken ct = default);
}
