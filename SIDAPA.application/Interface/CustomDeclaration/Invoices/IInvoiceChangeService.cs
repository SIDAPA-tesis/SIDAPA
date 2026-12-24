using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

/// <summary>
/// Registro de cambios de una factura leída: quién, cuándo y el valor antes y después (HU-07, SCRUM-79).
/// Quien guarda la corrección (SCRUM-78) le pasa la copia de antes y la de después; para que el cambio y su registro
/// se guarden juntos, llámalo dentro de la misma transacción de <c>IUnitOfWork</c>.
/// </summary>
public interface IInvoiceChangeService
{
    /// <summary>Registra los datos generales que cambiaron. Regresa cuántos cambios se guardaron (0 si ninguno).</summary>
    Task<int> RecordHeaderEditAsync(InvoiceEntity before, InvoiceEntity after, int userId, CancellationToken ct = default);

    /// <summary>Registra los datos del renglón que cambiaron. Regresa cuántos cambios se guardaron (0 si ninguno).</summary>
    Task<int> RecordLineEditAsync(InvoiceLineEntity before, InvoiceLineEntity after, int userId, CancellationToken ct = default);

    Task<IReadOnlyList<InvoiceChangeDto>> GetHistoryAsync(int invoiceId, CancellationToken ct = default);
}
