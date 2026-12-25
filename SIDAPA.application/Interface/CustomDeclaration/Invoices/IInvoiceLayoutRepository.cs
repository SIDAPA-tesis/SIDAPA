using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceLayoutRepository
{
    /// <summary>Números de factura de la referencia, sin los de documentos marcados con error o como faltantes.</summary>
    Task<IReadOnlySet<string>> GetInvoiceNumbersAsync(int referenciaId, CancellationToken ct = default);

    Task<int?> FindSupplierIdByNameAsync(string name, CancellationToken ct = default);

    /// <summary>Guarda el documento con todas sus facturas y filas no cargadas, o nada.</summary>
    Task AddAsync(DocumentEntity document, IReadOnlyList<InvoiceEntity> invoices,
        IReadOnlyList<SkippedLayoutRowEntity> skippedRows, CancellationToken ct = default);

    /// <returns><c>null</c> si el documento no existe o no es un layout cargado.</returns>
    Task<InvoiceLayoutLoadDto?> GetLoadAsync(int documentId, CancellationToken ct = default);
}
