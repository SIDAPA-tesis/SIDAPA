using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.External.CloudStorage;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

/// <summary>Lee con sidapa-reader las facturas del expediente y las guarda como Factura y Renglones (HU-06 / SCRUM-73).</summary>
public class InvoiceReadingService(
    IInvoiceRepository invoices,
    ITaxScanClient reader,
    ICloudStorageService cloudStorage) : IInvoiceReadingService
{
    public async Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetPendingAsync(CancellationToken ct = default) =>
        (await invoices.GetUnreadInvoiceDocumentsAsync(ct))
            .Where(document => InvoiceReadingRule.IsReadable(document.FileName))
            .ToList();

    public async Task ReadAsync(UnreadInvoiceDocumentDto document, CancellationToken ct = default)
    {
        var reading = await ReadFromBucketAsync(document, ct);
        var activeCodes = await invoices.FilterActiveCodesAsync(ReadInvoiceMapper.RequestedCodes(reading), ct);
        var existingSupplierId = await FindExistingSupplierIdAsync(reading.Supplier, ct);

        var invoice = new ReadInvoiceMapper(activeCodes, existingSupplierId).ToInvoice(reading, document);

        await invoices.AddAsync(invoice, ct);
    }

    private async Task<InvoiceReadResultDto> ReadFromBucketAsync(UnreadInvoiceDocumentDto document, CancellationToken ct)
    {
        var download = await cloudStorage.DownloadAsync(document.BucketPath, ct);
        await using var content = download.Content;
        return await reader.ReadInvoiceAsync(content, document.FileName, ct);
    }

    private async Task<int?> FindExistingSupplierIdAsync(SupplierDto? supplier, CancellationToken ct)
    {
        var taxId = supplier?.TaxId?.Trim();
        return string.IsNullOrEmpty(taxId) ? null : await invoices.FindSupplierIdByTaxIdAsync(taxId, ct);
    }
}
