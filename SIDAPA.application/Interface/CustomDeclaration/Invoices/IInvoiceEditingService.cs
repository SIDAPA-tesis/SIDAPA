using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

/// <summary>HU-07 (SCRUM-78, SCRUM-80): el Capturador corrige la factura leída y la confirma.</summary>
public interface IInvoiceEditingService
{
    Task<InvoiceHeaderOptionsDto> GetHeaderOptionsAsync(CancellationToken ct = default);

    Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default);

    /// <returns>Cuántos datos cambiaron; 0 si se guardó igual.</returns>
    Task<int> UpdateHeaderAsync(UpdateInvoiceHeaderDto header, int userId, CancellationToken ct = default);

    Task<UpdatedInvoiceLineDto> UpdateLineAsync(UpdateInvoiceLineDto line, int userId, CancellationToken ct = default);

    /// <returns>El estatus al que pasó la referencia; <c>null</c> si no cambió (p. ej. faltan facturas por confirmar).</returns>
    Task<ReferenciaStatusEnum?> ConfirmAsync(int documentId, int userId, CancellationToken ct = default);
}
