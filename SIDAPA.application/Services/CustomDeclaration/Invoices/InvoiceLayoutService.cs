using SIDAPA.application.DTOs.Core.Documents;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.Core.Persistence;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CoreException;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

public class InvoiceLayoutService(
    IInvoiceLayoutRepository layouts,
    IInvoiceRepository invoices,
    IReferenciaRepository referencias,
    IDocumentService documents,
    IDocumentFileValidator fileValidator,
    ITaxScanClient reader,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IInvoiceLayoutService
{
    // Tipo factura: así cuenta para el estatus de la referencia y se abre en las pantallas de facturas.
    private const DocumentTypeEnum DocumentType = DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR;

    public Task<InvoiceLayoutLoadDto?> GetByDocumentAsync(int documentId, CancellationToken ct = default) =>
        layouts.GetLoadAsync(documentId, ct);

    public async Task<InvoiceLayoutLoadDto> LoadAsync(LoadInvoiceLayoutDto upload, CancellationToken ct = default)
    {
        InvoiceLayoutRule.EnsureIsExcel(upload.FileName);
        var referencia = await referencias.GetByIdAsync(upload.ReferenciaId, ct)
            ?? throw new ReferenciaNotFoundException(upload.ReferenciaId);
        InvoiceLayoutRule.EnsureCanLoad((ReferenciaStatusEnum)referencia.StatusId);

        // Se lee antes de guardarlo: un archivo que no se puede leer no entra al expediente.
        var reading = await ReadAsync(upload, ct);
        if (reading.Invoices.Count == 0)
            throw new InvoiceLayoutEmptyException();
        var activeCodes = await invoices.FilterActiveCodesAsync(LayoutInvoiceMapper.RequestedCodes(reading.Invoices), ct);

        upload.Content.Position = 0;
        var stored = await documents.StoreFileAsync(new UploadDocumentDto(
            upload.ReferenciaId, DocumentType, upload.FileName, upload.SizeInBytes, upload.Content, upload.UserId), ct);
        int documentId;
        try
        {
            documentId = await SaveAsync(upload, reading, activeCodes, stored, ct);
        }
        catch
        {
            await documents.DeleteFileQuietlyAsync(stored.BucketPath);
            throw;
        }

        return await layouts.GetLoadAsync(documentId, ct)
            ?? throw new InvalidOperationException($"The layout of document {documentId} was not found after saving it.");
    }

    private async Task<LayoutReadResultDto> ReadAsync(LoadInvoiceLayoutDto upload, CancellationToken ct)
    {
        await fileValidator.ValidateAsync(upload.FileName, upload.SizeInBytes, upload.Content, ct);
        upload.Content.Position = 0;

        // Copia: HttpClient cierra el stream que manda, y este archivo todavía se tiene que subir al bucket.
        var copy = new MemoryStream();
        await upload.Content.CopyToAsync(copy, ct);
        copy.Position = 0;
        return await reader.ReadLayoutAsync(copy, upload.FileName, ct);
    }

    private async Task<int> SaveAsync(LoadInvoiceLayoutDto upload, LayoutReadResultDto reading, CatalogCodesDto activeCodes,
        StoredFileDto stored, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        // Con el candado, dos cargas del mismo archivo pasan una tras otra y la segunda ya ve las facturas de la primera.
        var status = await referencias.LockStatusAsync(upload.ReferenciaId, ct)
            ?? throw new ReferenciaNotFoundException(upload.ReferenciaId);
        InvoiceLayoutRule.EnsureCanLoad(status);

        var loadedNumbers = await layouts.GetInvoiceNumbersAsync(upload.ReferenciaId, ct);
        var pending = reading.Invoices.Where(invoice => !loadedNumbers.Contains(invoice.InvoiceNumber)).ToList();
        var repeated = reading.Invoices.Where(invoice => loadedNumbers.Contains(invoice.InvoiceNumber));
        if (pending.Count == 0)
            throw new InvoiceLayoutAlreadyLoadedException();

        var suppliers = await FindSuppliersAsync(pending, ct);
        var uploadedOn = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var document = ToDocument(upload, stored);
        await layouts.AddAsync(
            document,
            pending.Select(invoice => new LayoutInvoiceMapper(activeCodes, uploadedOn)
                .ToInvoice(invoice, upload.ReferenciaId, name => SupplierOf(suppliers, name), reading.Warnings)).ToList(),
            [.. repeated.Select(ToSkippedRow), .. reading.SkippedRows.Select(ToSkippedRow)],
            ct);

        await transaction.CommitAsync(ct);
        return document.Id;
    }

    private async Task<Dictionary<string, SupplierEntity>> FindSuppliersAsync(
        IEnumerable<LayoutInvoiceDto> pending, CancellationToken ct)
    {
        var suppliers = new Dictionary<string, SupplierEntity>(StringComparer.OrdinalIgnoreCase);
        var names = pending.Select(invoice => invoice.SupplierName?.Trim()).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            if (await layouts.FindSupplierIdByNameAsync(name, ct) is { } id)
                suppliers[name] = new SupplierEntity { Id = id, Name = name };
        }

        return suppliers;
    }

    private static SupplierEntity SupplierOf(Dictionary<string, SupplierEntity> suppliers, string name)
    {
        if (!suppliers.TryGetValue(name, out var supplier))
            suppliers[name] = supplier = new SupplierEntity { Name = name };
        return supplier;
    }

    private static DocumentEntity ToDocument(LoadInvoiceLayoutDto upload, StoredFileDto stored) => new()
    {
        ReferenciaId = upload.ReferenciaId,
        DocumentTypeId = (short)DocumentType,
        FileName = stored.FileName,
        BucketPath = stored.BucketPath,
        SizeInBytes = (int)stored.SizeInBytes,   // ya validado: máximo 20 MB
        Status = nameof(DocumentStatusEnum.RECIBIDO),
        UploadedByUserId = upload.UserId,
        UploadedAt = stored.UploadedAt
    };

    private static SkippedLayoutRowEntity ToSkippedRow(LayoutInvoiceDto repeated) => new()
    {
        Sheet = InvoiceLayoutRule.InvoicesSheet,
        RowNumber = repeated.Row,
        InvoiceNumber = Cut(repeated.InvoiceNumber, InvoiceReadingRule.MaxInvoiceNumberLength),
        Reason = $"La factura ya está cargada en la referencia: no se volvió a cargar, ni sus renglones ({repeated.Lines.Count})."
    };

    private static SkippedLayoutRowEntity ToSkippedRow(LayoutSkippedRowDto row) => new()
    {
        Sheet = Cut(row.Sheet, InvoiceLayoutRule.MaxSheetLength)!,
        RowNumber = row.Row,
        InvoiceNumber = Cut(row.InvoiceNumber, InvoiceReadingRule.MaxInvoiceNumberLength),
        LineNumber = Cut(row.LineNumber, InvoiceReadingRule.MaxInvoiceNumberLength),
        Reason = Cut(row.Reason, InvoiceLayoutRule.MaxReasonLength)!
    };

    private static string? Cut(string? text, int maxLength) => text?.Length > maxLength ? text[..maxLength] : text;
}
