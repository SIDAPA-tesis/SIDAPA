using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

/// <summary>Convierte en entidades la lectura de una factura en XML, PDF u OCR.</summary>
internal sealed class ReadInvoiceMapper(CatalogCodesDto activeCodes, int? existingSupplierId) : InvoiceMapper(activeCodes)
{
    public static CatalogCodesDto RequestedCodes(InvoiceReadResultDto reading) => new(
        CodesOf([reading.Currency]),
        CodesOf([reading.Incoterm]),
        CodesOf(reading.Lines.Select(line => UnitCodeOf(line.Unit))),
        CodesOf([reading.Supplier?.Country, .. reading.Lines.Select(line => line.OriginCountry)]));

    public InvoiceEntity ToInvoice(InvoiceReadResultDto reading, UnreadInvoiceDocumentDto document)
    {
        var invoice = new InvoiceEntity
        {
            ReferenciaId = document.ReferenciaId,
            DocumentId = document.DocumentId,
            SupplierId = existingSupplierId,
            Supplier = existingSupplierId is null ? ToSupplier(reading.Supplier) : null,
            InvoiceNumber = Fit(reading.InvoiceNumber, InvoiceReadingRule.MaxInvoiceNumberLength, "el número de factura"),
            InvoiceDate = reading.InvoiceDate,
            CurrencyCode = Active(reading.Currency, ActiveCodes.Currencies, "la moneda", CurrencyCatalog),
            IncotermCode = Active(reading.Incoterm, ActiveCodes.Incoterms, "el incoterm", IncotermCatalog),
            ValueInCurrency = reading.Total,
            ReadSource = reading.ReadSource,
            FieldConfidence = ValidConfidence(reading.FieldConfidence),
            Lines = reading.Lines.Select((line, index) => ToLine(line, index + 1)).ToList()
        };
        invoice.ReadWarnings = [.. reading.Warnings, .. Warnings];
        if (InvoiceTotalRule.Warning(reading.Total, reading.Lines.Select(line => line.Amount)) is { } difference)
            invoice.ReadWarnings.Add(difference);
        return invoice;
    }

    private SupplierEntity? ToSupplier(SupplierDto? supplier)
    {
        if (supplier is null || new[] { supplier.Name, supplier.TaxId, supplier.Address, supplier.Country }.All(string.IsNullOrWhiteSpace))
            return null;

        return new SupplierEntity
        {
            Name = Fit(supplier.Name, InvoiceReadingRule.MaxSupplierNameLength, "el nombre del proveedor"),
            TaxId = Fit(supplier.TaxId, InvoiceReadingRule.MaxSupplierTaxIdLength, "la identificación fiscal del proveedor"),
            Address = Fit(supplier.Address, InvoiceReadingRule.MaxSupplierAddressLength, "el domicilio del proveedor"),
            CountryCode = Active(supplier.Country, ActiveCodes.Countries, "el país del proveedor", CountryCatalog)
        };
    }

    private InvoiceLineEntity ToLine(InvoiceLineDto line, int lineNumber) => new()
    {
        PartNumber = Fit(line.PartNumber, InvoiceReadingRule.MaxPartNumberLength, "el número de parte", lineNumber),
        Description = Fit(line.Description, InvoiceReadingRule.MaxDescriptionLength, "la descripción", lineNumber),
        Quantity = line.Quantity,
        UnitCode = Active(UnitCodeOf(line.Unit), ActiveCodes.Units, "la unidad", UnitCatalog, lineNumber),
        UnitPrice = line.UnitPrice,
        Amount = line.Amount,
        OriginCountryCode = Active(line.OriginCountry, ActiveCodes.Countries, "el país de origen", CountryCatalog, lineNumber),
        Confidence = line.Confidence,
        FieldConfidence = ValidConfidence(line.FieldConfidence)
    };

    // Un % fuera de 0–100 no es una seguridad de lectura: se descarta en vez de resaltar (o no) con un dato falso.
    private static Dictionary<string, decimal> ValidConfidence(IReadOnlyDictionary<string, decimal>? confidence) =>
        confidence?
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && InvoiceReadingRule.IsValidConfidence(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value)
        ?? [];
}
