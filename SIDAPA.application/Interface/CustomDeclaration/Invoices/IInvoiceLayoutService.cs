using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

/// <summary>HU-08 (SCRUM-82): carga a la referencia las facturas del layout de Excel.</summary>
public interface IInvoiceLayoutService
{
    /// <summary>
    /// Lee el archivo, lo guarda en el expediente y crea sus facturas. Lo que no se puede cargar se guarda con su motivo.
    /// Si el archivo no se puede leer o no aporta ninguna factura nueva, lanza <c>DomainException</c> y no guarda nada.
    /// </summary>
    Task<InvoiceLayoutLoadDto> LoadAsync(LoadInvoiceLayoutDto upload, CancellationToken ct = default);

    /// <returns><c>null</c> si el documento no existe o no es un layout cargado.</returns>
    Task<InvoiceLayoutLoadDto?> GetByDocumentAsync(int documentId, CancellationToken ct = default);
}
