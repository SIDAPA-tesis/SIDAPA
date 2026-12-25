using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.infraestructure.Persistence;

namespace SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;

/// <summary>Facturas cargadas desde el layout de Excel y las filas que no se cargaron (HU-08 / SCRUM-82).</summary>
public class InvoiceLayoutRepository(SidapaDbContext context) : IInvoiceLayoutRepository
{
    public async Task<IReadOnlySet<string>> GetInvoiceNumbersAsync(int referenciaId, CancellationToken ct = default)
    {
        var numbers = await context.Invoices
            .Where(i => i.ReferenciaId == referenciaId
                        && i.InvoiceNumber != null
                        && (i.Document == null
                            || (i.Document.Status != nameof(DocumentStatusEnum.ERROR)
                                && i.Document.Status != nameof(DocumentStatusEnum.FALTANTE))))
            .Select(i => i.InvoiceNumber!)
            .ToListAsync(ct);
        return numbers.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public Task<int?> FindSupplierIdByNameAsync(string name, CancellationToken ct = default) =>
        context.Suppliers
            .Where(s => s.Name != null && s.Name.ToLower() == name.ToLower())
            .OrderBy(s => s.Id)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync(ct);

    public async Task AddAsync(DocumentEntity document, IReadOnlyList<InvoiceEntity> invoices,
        IReadOnlyList<SkippedLayoutRowEntity> skippedRows, CancellationToken ct = default)
    {
        foreach (var invoice in invoices)
            invoice.Document = document;
        foreach (var row in skippedRows)
            row.Document = document;

        context.Invoices.AddRange(invoices);
        context.SkippedLayoutRows.AddRange(skippedRows);
        await context.SaveChangesAsync(ct);
    }

    public async Task<InvoiceLayoutLoadDto?> GetLoadAsync(int documentId, CancellationToken ct = default)
    {
        var document = await context.Documents
            .Where(d => d.Id == documentId
                        && context.Invoices.Any(i => i.DocumentId == d.Id && i.ReadSource == InvoiceLayoutRule.ReadSource))
            .Select(d => new InvoiceDocumentDto(d.Id, d.FileName, d.ReferenciaId, d.Referencia.ReferenciaNumber))
            .FirstOrDefaultAsync(ct);
        if (document is null)
            return null;

        var invoices = await context.Invoices
            .AsNoTracking()
            .Where(i => i.DocumentId == documentId)
            .OrderBy(i => i.Id)
            .Select(i => new
            {
                i.Id, i.InvoiceNumber, i.CurrencyCode, i.ValueInCurrency, i.ReadWarnings, i.IsConfirmed,
                Amounts = i.Lines.Select(line => line.Amount).ToList(),
                Identificadores = i.Lines.SelectMany(line => line.Identificadores).Count(),
                Permits = i.Lines.SelectMany(line => line.Permits).Count(),
                Series = i.Lines.SelectMany(line => line.Series).Count()
            })
            .ToListAsync(ct);
        var skippedRows = await context.SkippedLayoutRows
            .Where(row => row.DocumentId == documentId)
            .OrderBy(row => row.Id)
            .Select(row => new SkippedLayoutRowDto(row.Sheet, row.RowNumber, row.InvoiceNumber, row.LineNumber, row.Reason))
            .ToListAsync(ct);

        return new InvoiceLayoutLoadDto(
            document,
            invoices.Select(i => new LoadedInvoiceDto(i.Id, i.InvoiceNumber, i.Amounts.Count, i.CurrencyCode, i.ValueInCurrency,
                InvoiceTotalRule.LinesTotal(i.Amounts), i.ReadWarnings, i.IsConfirmed, i.Identificadores, i.Permits, i.Series)).ToList(),
            skippedRows);
    }
}
