using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

/// <summary>Pasa la referencia a Factura leída y a Factura confirmada según el avance de sus facturas (HU-06, HU-07).</summary>
public interface IInvoiceStatusService
{
    /// <summary>
    /// Avanza la referencia hasta donde lo permitan sus facturas; llamarlo de más no hace nada. Va dentro de una
    /// transacción de <c>IUnitOfWork</c>: el candado de la referencia evita que las dos últimas confirmaciones,
    /// hechas a la vez, crean cada una que todavía falta la otra.
    /// </summary>
    /// <returns>El último estatus al que pasó; <c>null</c> si no cambió.</returns>
    Task<ReferenciaStatusEnum?> AdvanceAsync(int referenciaId, int userId, CancellationToken ct = default);

    /// <summary>Avanza todas las referencias que ya tienen sus facturas leídas. Regresa cuántas cambiaron.</summary>
    Task<int> AdvanceFullyReadAsync(CancellationToken ct = default);
}
