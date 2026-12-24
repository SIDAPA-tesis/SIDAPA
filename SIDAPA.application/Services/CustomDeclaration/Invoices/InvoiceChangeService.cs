using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

public class InvoiceChangeService(IInvoiceChangeRepository changes, TimeProvider clock) : IInvoiceChangeService
{
    public Task<int> RecordHeaderEditAsync(InvoiceEntity before, InvoiceEntity after, int userId, CancellationToken ct = default)
    {
        if (before.Id != after.Id)
            throw new ArgumentException("Las dos copias deben ser de la misma factura.", nameof(after));

        return SaveAsync(after.Id, invoiceLineId: null, InvoiceChangeRule.HeaderChanges(before, after), userId, ct);
    }

    public Task<int> RecordLineEditAsync(InvoiceLineEntity before, InvoiceLineEntity after, int userId, CancellationToken ct = default)
    {
        if (before.Id != after.Id || before.InvoiceId != after.InvoiceId)
            throw new ArgumentException("Las dos copias deben ser del mismo renglón de la misma factura.", nameof(after));

        return SaveAsync(after.InvoiceId, after.Id, InvoiceChangeRule.LineChanges(before, after), userId, ct);
    }

    public Task<IReadOnlyList<InvoiceChangeDto>> GetHistoryAsync(int invoiceId, CancellationToken ct = default) =>
        changes.GetByInvoiceAsync(invoiceId, ct);

    private async Task<int> SaveAsync(int invoiceId, int? invoiceLineId, IReadOnlyList<FieldChange> fieldChanges,
        int userId, CancellationToken ct)
    {
        if (fieldChanges.Count == 0)
            return 0;

        // Todos los datos de una misma corrección llevan la misma fecha: así se leen como un solo cambio.
        var changedAt = UtcNow();
        var entities = fieldChanges
            .Select(change => new InvoiceChangeEntity
            {
                InvoiceId = invoiceId,
                InvoiceLineId = invoiceLineId,
                Field = change.Field,
                OldValue = change.OldValue,
                NewValue = change.NewValue,
                ChangedByUserId = userId,
                ChangedAt = changedAt
            })
            .ToList();

        await changes.AddRangeAsync(entities, ct);
        return entities.Count;
    }

    // UTC sin zona: la columna es "timestamp without time zone". El reloj entra por DI (TimeProvider.System).
    private DateTime UtcNow() => DateTime.SpecifyKind(clock.GetUtcNow().UtcDateTime, DateTimeKind.Unspecified);
}
