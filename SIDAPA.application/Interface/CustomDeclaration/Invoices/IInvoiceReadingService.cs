using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IInvoiceReadingService
{
    Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetPendingAsync(CancellationToken ct = default);
    Task ReadAsync(UnreadInvoiceDocumentDto document, CancellationToken ct = default);
}
