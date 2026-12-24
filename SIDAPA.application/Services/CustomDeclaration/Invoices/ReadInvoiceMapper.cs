using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

/// <summary>
/// Convierte la lectura en entidades. Un código que no está vigente en su catálogo o un texto más largo que su columna
/// no se pierde en silencio: queda un aviso para el Capturador.
/// </summary>
internal sealed class ReadInvoiceMapper(CatalogCodesDto activeCodes, int? existingSupplierId)
{
    private const string CurrencyCatalog = "catálogo de monedas (Apéndice 5)";
    private const string IncotermCatalog = "catálogo de incoterms (Apéndice 14)";
    private const string UnitCatalog = "catálogo de unidades de medida (Apéndice 7)";
    private const string CountryCatalog = "catálogo de países (Apéndice 4)";

    private readonly List<string> _warnings = [];
    private readonly Dictionary<string, List<int>> _lineNumbersByWarning = [];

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
            CurrencyCode = Active(reading.Currency, activeCodes.Currencies, "la moneda", CurrencyCatalog),
            IncotermCode = Active(reading.Incoterm, activeCodes.Incoterms, "el incoterm", IncotermCatalog),
            ValueInCurrency = reading.Total,
            ReadSource = reading.ReadSource,
            FieldConfidence = ValidConfidence(reading.FieldConfidence),
            Lines = reading.Lines.Select((line, index) => ToLine(line, index + 1)).ToList()
        };
        invoice.ReadWarnings = [.. reading.Warnings, .. _warnings, .. LineWarnings()];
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
            CountryCode = Active(supplier.Country, activeCodes.Countries, "el país del proveedor", CountryCatalog)
        };
    }

    private InvoiceLineEntity ToLine(InvoiceLineDto line, int lineNumber) => new()
    {
        PartNumber = Fit(line.PartNumber, InvoiceReadingRule.MaxPartNumberLength, "el número de parte", lineNumber),
        Description = Fit(line.Description, InvoiceReadingRule.MaxDescriptionLength, "la descripción", lineNumber),
        Quantity = line.Quantity,
        UnitCode = Active(UnitCodeOf(line.Unit), activeCodes.Units, "la unidad", UnitCatalog, lineNumber),
        UnitPrice = line.UnitPrice,
        Amount = line.Amount,
        OriginCountryCode = Active(line.OriginCountry, activeCodes.Countries, "el país de origen", CountryCatalog, lineNumber),
        Confidence = line.Confidence,
        FieldConfidence = ValidConfidence(line.FieldConfidence)
    };

    // Un % fuera de 0–100 no es una seguridad de lectura: se descarta en vez de resaltar (o no) con un dato falso.
    private static Dictionary<string, decimal> ValidConfidence(IReadOnlyDictionary<string, decimal>? confidence) =>
        confidence?
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && InvoiceReadingRule.IsValidConfidence(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value)
        ?? [];

    private string? Fit(string? value, int maxLength, string label, int? lineNumber = null)
    {
        var text = Clean(value);
        if (text is null || text.Length <= maxLength)
            return text;

        Warn($"Se recortó {label} a {maxLength} caracteres.", lineNumber);
        return text[..maxLength];
    }

    private string? Active(string? value, IReadOnlySet<string> active, string label, string catalog, int? lineNumber = null)
    {
        var code = Clean(value);
        if (code is null || active.Contains(code))
            return code;

        Warn($"No se guardó {label} «{code}»: no está vigente en el {catalog}.", lineNumber);
        return null;
    }

    private void Warn(string warning, int? lineNumber)
    {
        if (lineNumber is null)
        {
            _warnings.Add(warning);
            return;
        }

        if (!_lineNumbersByWarning.TryGetValue(warning, out var lineNumbers))
            _lineNumbersByWarning[warning] = lineNumbers = [];
        lineNumbers.Add(lineNumber.Value);
    }

    private IEnumerable<string> LineWarnings() =>
        _lineNumbersByWarning.Select(pair => $"{pair.Key} Renglones: {string.Join(", ", pair.Value)}.");

    private static string? UnitCodeOf(string? unit) =>
        Clean(unit) is { } code ? InvoiceReadingRule.NormalizeUnitCode(code) : null;

    private static HashSet<string> CodesOf(IEnumerable<string?> values) => values.Select(Clean).OfType<string>().ToHashSet();

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
