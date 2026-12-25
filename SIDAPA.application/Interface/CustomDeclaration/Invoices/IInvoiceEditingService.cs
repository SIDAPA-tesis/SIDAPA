using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

/// <summary>HU-07 (SCRUM-78): el Capturador corrige los renglones de la factura leída y la confirma.</summary>
public interface IInvoiceEditingService
{
    Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default);

    Task<UpdatedInvoiceLineDto> UpdateLineAsync(UpdateInvoiceLineDto line, int userId, CancellationToken ct = default);

    /// <returns>El estatus al que pasó la referencia; <c>null</c> si no cambió (p. ej. faltan facturas por confirmar).</returns>
    Task<ReferenciaStatusEnum?> ConfirmAsync(int documentId, int userId, CancellationToken ct = default);
}
