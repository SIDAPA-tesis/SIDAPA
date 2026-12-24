using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.test.Fakes;

/// <summary>Tabla ope_cambio_factura en memoria. El nombre del usuario sale de <see cref="UserNames"/>.</summary>
public sealed class FakeInvoiceChangeRepository : IInvoiceChangeRepository
{
    public List<InvoiceChangeEntity> Saved { get; } = [];

    /// <summary>Cuántas veces se guardó (una por corrección, aunque traiga varios datos).</summary>
    public int SaveCalls { get; private set; }

    public Dictionary<int, string> UserNames { get; } = [];

    public Task AddRangeAsync(IReadOnlyCollection<InvoiceChangeEntity> changes, CancellationToken ct = default)
    {
        SaveCalls++;
        foreach (var change in changes)
        {
            change.Id = Saved.Count + 1;
            Saved.Add(change);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<InvoiceChangeDto>> GetByInvoiceAsync(int invoiceId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<InvoiceChangeDto>>(Saved
            .Where(x => x.InvoiceId == invoiceId)
            .OrderByDescending(x => x.ChangedAt)
            .ThenBy(x => x.Id)
            .Select(x => new InvoiceChangeDto(x.Id, x.InvoiceId, x.InvoiceLineId, x.Field, x.OldValue, x.NewValue,
                x.ChangedByUserId, UserNames.GetValueOrDefault(x.ChangedByUserId, "?"), x.ChangedAt))
            .ToList());
}
