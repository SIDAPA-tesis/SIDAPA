using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceRepository
{
    Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetUnreadInvoiceDocumentsAsync(CancellationToken ct = default);
    Task<int?> FindSupplierIdByTaxIdAsync(string taxId, CancellationToken ct = default);
    Task<CatalogCodesDto> FilterActiveCodesAsync(CatalogCodesDto codes, CancellationToken ct = default);
    Task AddAsync(InvoiceEntity invoice, CancellationToken ct = default);

    /// <returns><c>null</c> si el documento no existe o no es de tipo factura.</returns>
    Task<InvoiceDocumentDto?> GetInvoiceDocumentAsync(int documentId, CancellationToken ct = default);
    Task<InvoiceEntity?> GetByDocumentIdAsync(InvoiceKey invoice, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentInvoiceDto>> GetDocumentInvoicesAsync(int documentId, CancellationToken ct = default);

    /// <summary>Por nombre de archivo; si el mismo archivo se subió varias veces, la última lectura.</summary>
    Task<IReadOnlyDictionary<string, InvoiceEntity>> GetLatestByFileNamesAsync(
        IReadOnlyCollection<string> fileNames, CancellationToken ct = default);

    /// <summary>
    /// La factura con sus renglones, rastreada por el contexto: lo que se cambie se guarda con <see cref="SaveChangesAsync"/>.
    /// Cárgala después de bloquear la referencia; antes podría traer datos que otro usuario ya cambió.
    /// </summary>
    Task<InvoiceEntity?> GetForEditAsync(InvoiceKey invoice, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Unidades y países vigentes en el Anexo 22.</summary>
    Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default);

    /// <summary>Monedas e incoterms vigentes en el Anexo 22.</summary>
    Task<InvoiceHeaderOptionsDto> GetHeaderOptionsAsync(CancellationToken ct = default);

    /// <summary>Sin los documentos marcados con error o como faltantes: esas facturas ya se reemplazaron.</summary>
    Task<InvoiceProgress> GetProgressAsync(int referenciaId, CancellationToken ct = default);

    /// <summary>Referencias en Expediente completo con todas sus facturas leídas, listas para pasar a Factura leída.</summary>
    Task<IReadOnlyList<ReadReferenciaDto>> GetFullyReadReferenciasAsync(CancellationToken ct = default);
}
