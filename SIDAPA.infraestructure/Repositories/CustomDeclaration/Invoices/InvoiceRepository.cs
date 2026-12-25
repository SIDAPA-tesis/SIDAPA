using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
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

    public Task<InvoiceEntity?> GetByDocumentIdAsync(InvoiceKey invoice, CancellationToken ct = default) =>
        FindAsync(
            InvoicesWithDetail()
                .Include(i => i.Lines).ThenInclude(line => line.Identificadores)
                .Include(i => i.Lines).ThenInclude(line => line.Permits)
                .Include(i => i.Lines).ThenInclude(line => line.Series)
                // En una sola consulta, las tres listas de cada renglón se multiplicarían entre sí.
                .AsSplitQuery(),
            invoice, ct);

    public async Task<IReadOnlyList<DocumentInvoiceDto>> GetDocumentInvoicesAsync(int documentId, CancellationToken ct = default) =>
        await context.Invoices
            .Where(i => i.DocumentId == documentId)
            .OrderBy(i => i.Id)
            .Select(i => new DocumentInvoiceDto(i.Id, i.InvoiceNumber, i.IsConfirmed))
            .ToListAsync(ct);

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

    public Task<InvoiceEntity?> GetForEditAsync(InvoiceKey invoice, CancellationToken ct = default) =>
        FindAsync(context.Invoices.Include(i => i.Lines), invoice, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);

    public async Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default) => new(
        await context.UnitsOfMeasure.Where(u => u.IsActive).OrderBy(u => u.Description)
            .Select(u => new CatalogOptionDto(u.Code, u.Description)).ToListAsync(ct),
        await context.Countries.Where(c => c.IsActive).OrderBy(c => c.Name)
            .Select(c => new CatalogOptionDto(c.Code, c.Name)).ToListAsync(ct));

    public async Task<InvoiceHeaderOptionsDto> GetHeaderOptionsAsync(CancellationToken ct = default) => new(
        await context.Currencies.Where(c => c.IsActive).OrderBy(c => c.Code)
            .Select(c => new CatalogOptionDto(c.Code, c.Name)).ToListAsync(ct),
        await context.Incoterms.Where(i => i.IsActive).OrderBy(i => i.Code)
            .Select(i => new CatalogOptionDto(i.Code, i.Description)).ToListAsync(ct));

    public async Task<InvoiceProgress> GetProgressAsync(int referenciaId, CancellationToken ct = default)
    {
        var documents = await CountedInvoiceDocuments()
            .Where(d => d.ReferenciaId == referenciaId)
            .Select(d => new
            {
                IsRead = context.Invoices.Any(i => i.DocumentId == d.Id),
                // Todas: el layout de Excel trae varias facturas en un documento.
                IsConfirmed = context.Invoices.Any(i => i.DocumentId == d.Id)
                              && !context.Invoices.Any(i => i.DocumentId == d.Id && !i.IsConfirmed)
            })
            .ToListAsync(ct);
        return new InvoiceProgress(documents.Count, documents.Count(d => d.IsRead), documents.Count(d => d.IsConfirmed));
    }

    public async Task<IReadOnlyList<ReadReferenciaDto>> GetFullyReadReferenciasAsync(CancellationToken ct = default)
    {
        var documents = CountedInvoiceDocuments();
        return await context.Referencias
            .Where(r => r.StatusId == (short)ReferenciaStatusEnum.EXPEDIENTE_COMPLETO
                        && r.CapturadorId != null
                        && documents.Any(d => d.ReferenciaId == r.Id)
                        && !documents.Any(d => d.ReferenciaId == r.Id
                                                               && !context.Invoices.Any(i => i.DocumentId == d.Id)))
            .OrderBy(r => r.Id)
            .Select(r => new ReadReferenciaDto(r.Id, r.CapturadorId!.Value))
            .ToListAsync(ct);
    }

    private IQueryable<DocumentEntity> CountedInvoiceDocuments() =>
        context.Documents.AsNoTracking().Where(d =>
            d.DocumentTypeId == (short)DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR
            && d.Status != nameof(DocumentStatusEnum.ERROR)
            && d.Status != nameof(DocumentStatusEnum.FALTANTE));

    private static Task<InvoiceEntity?> FindAsync(IQueryable<InvoiceEntity> source, InvoiceKey invoice, CancellationToken ct) =>
        source
            .Where(i => i.DocumentId == invoice.DocumentId && (invoice.InvoiceId == null || i.Id == invoice.InvoiceId))
            .OrderBy(i => i.Id)
            .FirstOrDefaultAsync(ct);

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
