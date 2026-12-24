using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.Core.Persistence;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.Core;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

public class InvoiceStatusService(
    IInvoiceRepository invoices,
    IReferenciaRepository referencias,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IInvoiceStatusService
{
    private const string ReadComment = "Cambio automático: el sistema leyó todas las facturas.";
    private const string ConfirmedComment = "El Capturador confirmó todas las facturas.";

    public async Task<ReferenciaStatusEnum?> AdvanceAsync(int referenciaId, int userId, CancellationToken ct = default)
    {
        if (await referencias.LockStatusAsync(referenciaId, ct) is not { } status)
            return null;

        var progress = await invoices.GetProgressAsync(referenciaId, ct);
        ReferenciaStatusEnum? reached = null;
        while (InvoiceStatusRule.NextStatus(status, progress) is { } next)
        {
            ReferenciaStatusFlow.EnsureCanChange(status, next);
            var comment = next == ReferenciaStatusEnum.FACTURA_LEIDA ? ReadComment : ConfirmedComment;
            if (!await referencias.ChangeStatusAsync(referenciaId, status, next, userId, comment, UtcNow(), ct))
                break;
            reached = status = next;
        }

        return reached;
    }

    public async Task<int> AdvanceFullyReadAsync(CancellationToken ct = default)
    {
        var advanced = 0;
        foreach (var referencia in await invoices.GetFullyReadReferenciasAsync(ct))
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
            // La bitácora exige un usuario: el cambio automático queda a nombre del Capturador que lleva la referencia.
            if (await AdvanceAsync(referencia.ReferenciaId, referencia.CapturadorId, ct) is not null)
                advanced++;
            await transaction.CommitAsync(ct);
        }

        return advanced;
    }

    // UTC sin zona: la columna es "timestamp without time zone".
    private DateTime UtcNow() => DateTime.SpecifyKind(clock.GetUtcNow().UtcDateTime, DateTimeKind.Unspecified);
}
