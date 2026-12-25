using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

/// <summary>Consulta de la factura leída y de la precisión de la lectura con el juego de prueba (HU-06 / SCRUM-75).</summary>
public class InvoiceQueryService(IInvoiceRepository invoices, IExpectedInvoiceProvider expectedInvoices) : IInvoiceQueryService
{
    public async Task<ReadInvoiceDto?> GetByDocumentAsync(InvoiceKey key, CancellationToken ct = default)
    {
        var document = await invoices.GetInvoiceDocumentAsync(key.DocumentId, ct);
        if (document is null)
            return null;

        var invoice = await invoices.GetByDocumentIdAsync(key, ct);
        if (invoice is null)
            return key.InvoiceId is null ? new ReadInvoiceDto(document, null) : null;

        var documentInvoices = await invoices.GetDocumentInvoicesAsync(key.DocumentId, ct);
        return new ReadInvoiceDto(document, ToDetail(invoice), documentInvoices.Count > 1 ? documentInvoices : null);
    }

    public async Task<IReadOnlyList<InvoiceAccuracyItemDto>> GetAccuracyAsync(CancellationToken ct = default)
    {
        var expected = expectedInvoices.GetAll();
        var readByFileName = await invoices.GetLatestByFileNamesAsync(expected.Select(e => e.FileName).ToList(), ct);

        return expected
            .Select(e => readByFileName.TryGetValue(e.FileName, out var read)
                ? new InvoiceAccuracyItemDto(e.FileName, read.DocumentId, InvoiceAccuracyRule.Evaluate(e.Invoice, read))
                : new InvoiceAccuracyItemDto(e.FileName, null, null))
            .ToList();
    }

    private static InvoiceDetailDto ToDetail(InvoiceEntity invoice)
    {
        var lines = invoice.Lines
            .OrderBy(line => line.Id)
            .Select((line, index) => ToDetailLine(line, index + 1))
            .ToList();
        var linesTotal = InvoiceTotalRule.LinesTotal(lines.Select(line => line.Amount));

        return new InvoiceDetailDto(
            invoice.InvoiceNumber,
            invoice.InvoiceDate,
            invoice.CurrencyCode,
            invoice.IncotermCode,
            invoice.ValueInCurrency,
            invoice.ReadSource,
            invoice.Supplier is { } supplier
                ? new InvoiceDetailSupplierDto(supplier.Name, supplier.TaxId, supplier.Address, supplier.CountryCode)
                : null,
            lines,
            linesTotal,
            InvoiceTotalRule.Difference(invoice.ValueInCurrency, linesTotal),
            invoice.ReadWarnings,
            LowConfidence(invoice.FieldConfidence),
            invoice.IsConfirmed,
            InvoiceConfirmationRule.MissingFields(invoice));
    }

    private static InvoiceDetailLineDto ToDetailLine(InvoiceLineEntity line, int number) => new(
        line.Id,
        number,
        line.PartNumber,
        line.Description,
        line.Quantity,
        line.UnitCode,
        line.UnitPrice,
        line.Amount,
        line.OriginCountryCode,
        line.WeightKg,
        LowConfidence(line.FieldConfidence),
        line.LineNumber,
        line.Identificadores.OrderBy(item => item.Id)
            .Select(item => new InvoiceLineIdentificadorDto(item.Code, item.Complement1, item.Complement2, item.Complement3))
            .ToList(),
        line.Permits.OrderBy(item => item.Id)
            .Select(item => new InvoiceLinePermitDto(item.Code, item.DischargeSignature, item.PermitNumber, item.ValueInUsd, item.Quantity))
            .ToList(),
        line.Series.OrderBy(item => item.Id)
            .Select(item => new InvoiceLineSeriesDto(item.Brand, item.Model, item.Submodel, item.SerialNumber))
            .ToList());

    private static Dictionary<string, decimal> LowConfidence(Dictionary<string, decimal> fieldConfidence) =>
        fieldConfidence
            .Where(pair => InvoiceReadingRule.IsLowConfidence(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
}
