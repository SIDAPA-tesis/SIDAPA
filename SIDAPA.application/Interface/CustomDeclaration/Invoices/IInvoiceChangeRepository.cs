using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

/// <summary>ope_cambio_factura (SCRUM-79).</summary>
public interface IInvoiceChangeRepository
{
    /// <summary>Guarda los cambios. Si hay una transacción abierta (IUnitOfWork), se une a ella.</summary>
    Task AddRangeAsync(IReadOnlyCollection<InvoiceChangeEntity> changes, CancellationToken ct = default);

    /// <summary>Historial de la factura, el más reciente primero.</summary>
    Task<IReadOnlyList<InvoiceChangeDto>> GetByInvoiceAsync(int invoiceId, CancellationToken ct = default);
}
