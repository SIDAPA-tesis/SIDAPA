using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.infraestructure.Persistence;

namespace SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;

/// <summary>ope_factura, ope_renglon_factura y ope_proveedor leídos por sidapa-reader (HU-06 / SCRUM-73).</summary>
public class InvoiceRepository(SidapaDbContext context) : IInvoiceRepository
{
    public async Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetUnreadInvoiceDocumentsAsync(CancellationToken ct = default) =>
        await context.Documents
            .AsNoTracking()
            .Where(d => d.DocumentTypeId == (short)DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR
                        && !context.Invoices.Any(i => i.DocumentId == d.Id))
            .OrderBy(d => d.Id)
            .Select(d => new UnreadInvoiceDocumentDto(d.Id, d.ReferenciaId, d.FileName, d.BucketPath))
            .ToListAsync(ct);

    public Task<int?> FindSupplierIdByTaxIdAsync(string taxId, CancellationToken ct = default) =>
        context.Suppliers
            .AsNoTracking()
            .Where(s => s.TaxId == taxId)
            .OrderBy(s => s.Id)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<CatalogCodesDto> FilterActiveCodesAsync(CatalogCodesDto codes, CancellationToken ct = default) => new(
        await FilterAsync(context.Currencies.Where(c => c.IsActive).Select(c => c.Code), codes.Currencies, ct),
        await FilterAsync(context.Incoterms.Where(c => c.IsActive).Select(c => c.Code), codes.Incoterms, ct),
        await FilterAsync(context.UnitsOfMeasure.Where(c => c.IsActive).Select(c => c.Code), codes.Units, ct),
        await FilterAsync(context.Countries.Where(c => c.IsActive).Select(c => c.Code), codes.Countries, ct));

    public async Task AddAsync(InvoiceEntity invoice, CancellationToken ct = default)
    {
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync(ct);
    }

    public Task<InvoiceDocumentDto?> GetInvoiceDocumentAsync(int documentId, CancellationToken ct = default) =>
        context.Documents
            .AsNoTracking()
            .Where(d => d.Id == documentId
                        && d.DocumentTypeId == (short)DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR)
            .Select(d => new InvoiceDocumentDto(d.Id, d.FileName, d.ReferenciaId, d.Referencia.ReferenciaNumber))
            .FirstOrDefaultAsync(ct);

    public Task<InvoiceEntity?> GetByDocumentIdAsync(int documentId, CancellationToken ct = default) =>
        InvoicesWithDetail()
            .Where(i => i.DocumentId == documentId)
            .OrderByDescending(i => i.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<string, InvoiceEntity>> GetLatestByFileNamesAsync(
        IReadOnlyCollection<string> fileNames, CancellationToken ct = default)
    {
        var latestIds = context.Invoices
            .Where(i => i.Document != null && fileNames.Contains(i.Document.FileName))
            .GroupBy(i => i.Document!.FileName)
            .Select(group => group.Max(i => i.Id));

        return await InvoicesWithDetail()
            .Include(i => i.Document)
            .Where(i => latestIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Document!.FileName, ct);
    }

    private IQueryable<InvoiceEntity> InvoicesWithDetail() =>
        context.Invoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Supplier);

    private static async Task<IReadOnlySet<string>> FilterAsync(
        IQueryable<string> activeCodes, IReadOnlySet<string> requested, CancellationToken ct)
    {
        if (requested.Count == 0)
            return new HashSet<string>();

        var candidates = requested.ToArray();
        return (await activeCodes.Where(code => candidates.Contains(code)).ToListAsync(ct)).ToHashSet();
    }
}
