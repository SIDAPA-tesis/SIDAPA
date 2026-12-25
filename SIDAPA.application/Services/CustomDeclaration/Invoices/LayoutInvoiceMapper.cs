using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

/// <summary>
/// Convierte una factura del layout de Excel en entidades. A las celdas vacías les pone el valor por omisión que define el
/// layout y lo avisa, para que el Capturador no lo confunda con un dato del archivo.
/// </summary>
internal sealed class LayoutInvoiceMapper(CatalogCodesDto activeCodes, DateOnly uploadedOn) : InvoiceMapper(activeCodes)
{
    private const string TotalLabel = "el total de la factura";

    public static CatalogCodesDto RequestedCodes(IReadOnlyList<LayoutInvoiceDto> invoices)
    {
        var lines = invoices.SelectMany(invoice => invoice.Lines).ToList();
        return new CatalogCodesDto(
            CodesOf([InvoiceLayoutRule.DefaultCurrency, .. invoices.Select(invoice => invoice.Currency)]),
            CodesOf([InvoiceLayoutRule.DefaultIncoterm, .. invoices.Select(invoice => invoice.Incoterm)]),
            CodesOf(lines.Select(line => UnitCodeOf(line.Unit))),
            CodesOf([InvoiceLayoutRule.DefaultBillingCountry, .. invoices.Select(invoice => invoice.BillingCountry),
                .. lines.Select(line => line.OriginCountry)]));
    }

    /// <param name="supplierOf">Proveedor por nombre; las facturas de un archivo comparten el mismo.</param>
    public InvoiceEntity ToInvoice(LayoutInvoiceDto layout, int referenciaId, Func<string, SupplierEntity> supplierOf,
        IReadOnlyList<string> fileWarnings)
    {
        var supplierName = Fit(layout.SupplierName, InvoiceReadingRule.MaxSupplierNameLength, "el nombre del proveedor");
        if (supplierName is null)
            Warn("No se encontró el proveedor.");
        var supplier = supplierName is null ? null : supplierOf(supplierName);

        var invoice = new InvoiceEntity
        {
            ReferenciaId = referenciaId,
            // Un proveedor que ya existe solo se liga: como entidad nueva se volvería a insertar.
            SupplierId = supplier is { Id: > 0 } ? supplier.Id : null,
            Supplier = supplier is { Id: 0 } ? supplier : null,
            InvoiceNumber = Fit(layout.InvoiceNumber, InvoiceReadingRule.MaxInvoiceNumberLength, "el número de factura"),
            InvoiceDate = DateOf(layout),
            CurrencyCode = CodeOf(layout, LayoutField.Currency, layout.Currency, InvoiceLayoutRule.DefaultCurrency,
                ActiveCodes.Currencies, "la moneda", CurrencyCatalog),
            IncotermCode = CodeOf(layout, LayoutField.Incoterm, layout.Incoterm, InvoiceLayoutRule.DefaultIncoterm,
                ActiveCodes.Incoterms, "el incoterm", IncotermCatalog),
            BillingCountryCode = CodeOf(layout, LayoutField.BillingCountry, layout.BillingCountry,
                InvoiceLayoutRule.DefaultBillingCountry, ActiveCodes.Countries, "el país de facturación", CountryCatalog),
            ValueInCurrency = TotalOf(layout),
            Freight = InRange(layout.Freight, InvoiceLineRule.MaxAmount, "el valor de los fletes"),
            Insurance = InRange(layout.Insurance, InvoiceLineRule.MaxAmount, "el valor de los seguros"),
            Packaging = InRange(layout.Packaging, InvoiceLineRule.MaxAmount, "el valor de los embalajes"),
            OtherIncrementables = InRange(layout.OtherIncrementables, InvoiceLineRule.MaxAmount, "el valor de otros incrementables"),
            ValuationMethodCode = Fit(layout.ValuationMethod, InvoiceLayoutRule.MaxValuationMethodLength, "el método de valoración"),
            ReadSource = InvoiceLayoutRule.ReadSource,
            Lines = layout.Lines.Select((line, index) => ToLine(line, index + 1)).ToList()
        };
        invoice.ReadWarnings = [.. fileWarnings, .. layout.Warnings, .. Warnings];
        if (InvoiceTotalRule.Warning(invoice.ValueInCurrency, invoice.Lines.Select(line => line.Amount)) is { } difference)
            invoice.ReadWarnings.Add(difference);
        return invoice;
    }

    private DateOnly? DateOf(LayoutInvoiceDto layout)
    {
        if (!layout.BlankFields.Contains(LayoutField.InvoiceDate))
            return layout.InvoiceDate;

        Warn(InvoiceLayoutRule.DefaultNotice("la fecha de la factura", "la fecha en que se subió el archivo"));
        return uploadedOn;
    }

    private string? CodeOf(LayoutInvoiceDto layout, string field, string? value, string defaultCode,
        IReadOnlySet<string> active, string label, string catalog)
    {
        if (!layout.BlankFields.Contains(field))
            return Active(value, active, label, catalog);

        var code = Active(defaultCode, active, label, catalog);
        if (code is not null)
            Warn(InvoiceLayoutRule.DefaultNotice(label, $"{code}, su valor por omisión"));
        return code;
    }

    private decimal? TotalOf(LayoutInvoiceDto layout)
    {
        if (!layout.BlankFields.Contains(LayoutField.Total))
            return InRange(layout.Total, InvoiceLineRule.MaxAmount, TotalLabel);

        var total = layout.Lines.Count == 0 ? null : InvoiceTotalRule.LinesTotal(layout.Lines.Select(line => line.Amount));
        Warn(total is null
            ? $"No se encontró {TotalLabel}."
            : InvoiceLayoutRule.DefaultNotice(TotalLabel, "la suma de sus renglones"));
        return InRange(total, InvoiceLineRule.MaxAmount, TotalLabel);
    }

    // lineNumber es la posición en la factura, como la numera la pantalla. No es el LN, que puede tener huecos.
    private InvoiceLineEntity ToLine(LayoutLineDto line, int lineNumber)
    {
        var (fraccion, nico) = InvoiceLayoutRule.SplitFraccion(line.Fraccion);
        return new InvoiceLineEntity
        {
            LineNumber = line.LineNumber,
            PartNumber = Fit(line.PartNumber, InvoiceReadingRule.MaxPartNumberLength, "el número de parte", lineNumber),
            Description = Fit(line.Description, InvoiceReadingRule.MaxDescriptionLength, "la descripción", lineNumber),
            DescriptionEs = Fit(line.DescriptionEs, InvoiceReadingRule.MaxDescriptionLength, "la descripción en español", lineNumber),
            Fraccion = fraccion,
            Nico = nico,
            AppliesTradeAgreement = line.AppliesTradeAgreement,
            Quantity = InRange(line.Quantity, InvoiceLineRule.MaxQuantity, "la cantidad", lineNumber),
            UnitCode = Active(UnitCodeOf(line.Unit), ActiveCodes.Units, "la unidad", UnitCatalog, lineNumber),
            UnitPrice = InRange(line.UnitPrice, InvoiceLineRule.MaxUnitPrice, "el precio unitario", lineNumber),
            Amount = InRange(line.Amount, InvoiceLineRule.MaxAmount, "el importe", lineNumber),
            WeightKg = InRange(line.WeightKg, InvoiceLineRule.MaxWeight, "el peso", lineNumber),
            OriginCountryCode = Active(line.OriginCountry, ActiveCodes.Countries, "el país de origen", CountryCatalog, lineNumber),
            // Una celda de Excel se lee exacta.
            Confidence = InvoiceReadingRule.MaxConfidence,
            Identificadores = line.Identificadores.Select(item => ToIdentificador(item, lineNumber)).ToList(),
            Permits = line.Permits.Select(item => ToPermit(item, lineNumber)).ToList(),
            Series = line.Series.Select(item => ToSeries(item, lineNumber)).ToList()
        };
    }

    private InvoiceLineIdentificadorEntity ToIdentificador(LayoutIdentificadorDto item, int lineNumber) => new()
    {
        Code = Fit(item.Clave, InvoiceLayoutRule.MaxCodeLength, "la clave del identificador", lineNumber)!,
        Complement1 = Fit(item.Complement1, InvoiceLayoutRule.MaxComplementLength, "el complemento 1 del identificador", lineNumber),
        Complement2 = Fit(item.Complement2, InvoiceLayoutRule.MaxComplementLength, "el complemento 2 del identificador", lineNumber),
        Complement3 = Fit(item.Complement3, InvoiceLayoutRule.MaxComplementLength, "el complemento 3 del identificador", lineNumber)
    };

    private InvoiceLinePermitEntity ToPermit(LayoutPermitDto item, int lineNumber) => new()
    {
        Code = Fit(item.Clave, InvoiceLayoutRule.MaxCodeLength, "la clave del permiso", lineNumber)!,
        DischargeSignature = Fit(item.Signature, InvoiceLayoutRule.MaxPermitTextLength, "la firma del permiso", lineNumber),
        PermitNumber = Fit(item.PermitNumber, InvoiceLayoutRule.MaxPermitTextLength, "el número del permiso", lineNumber),
        ValueInUsd = InRange(item.ValueUsd, InvoiceLineRule.MaxAmount, "el valor en dólares del permiso", lineNumber),
        Quantity = InRange(item.Quantity, InvoiceLineRule.MaxQuantity, "la cantidad del permiso", lineNumber)
    };

    private InvoiceLineSeriesEntity ToSeries(LayoutSeriesDto item, int lineNumber) => new()
    {
        Brand = Fit(item.Brand, InvoiceLayoutRule.MaxSeriesTextLength, "la marca", lineNumber),
        Model = Fit(item.Model, InvoiceLayoutRule.MaxSeriesTextLength, "el modelo", lineNumber),
        Submodel = Fit(item.Submodel, InvoiceLayoutRule.MaxSeriesTextLength, "el submodelo", lineNumber),
        SerialNumber = Fit(item.SerialNumber, InvoiceLayoutRule.MaxSeriesTextLength, "el número de serie", lineNumber)
    };

    // Un número que no cabe en su columna haría fallar la carga de todo el archivo.
    private decimal? InRange(decimal? value, decimal max, string label, int? lineNumber = null)
    {
        if (value is null || Math.Abs(value.Value) <= max)
            return value;

        Warn($"No se guardó {label}: el número es demasiado grande.", lineNumber);
        return null;
    }
}
