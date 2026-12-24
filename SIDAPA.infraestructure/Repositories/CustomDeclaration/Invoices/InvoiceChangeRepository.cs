using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.infraestructure.Persistence;

namespace SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;

/// <summary>ope_cambio_factura (HU-07, SCRUM-79).</summary>
public class InvoiceChangeRepository(SidapaDbContext context) : IInvoiceChangeRepository
{
    public async Task AddRangeAsync(IReadOnlyCollection<InvoiceChangeEntity> changes, CancellationToken ct = default)
    {
        context.InvoiceChanges.AddRange(changes);
        await context.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<InvoiceChangeDto>> GetByInvoiceAsync(int invoiceId, CancellationToken ct = default) =>
        await context.InvoiceChanges
            .AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId)
            .OrderByDescending(x => x.ChangedAt)
            .ThenBy(x => x.Id)
            .Select(x => new InvoiceChangeDto(
                x.Id,
                x.InvoiceId,
                x.InvoiceLineId,
                x.Field,
                x.OldValue,
                x.NewValue,
                x.ChangedByUserId,
                x.ChangedByUser.Name,
                x.ChangedAt))
            .ToListAsync(ct);
}
