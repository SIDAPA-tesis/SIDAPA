using NSubstitute.ExceptionExtensions;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.application.test.Fakes;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.test.Services.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceReadingService"/>: de la factura en el bucket a Factura y Renglones (HU-06 / SCRUM-73).</summary>
public class InvoiceReadingServiceTests
{
    private const int DocumentId = 31;
    private const int ReferenciaId = 7;
    private const int ExistingSupplierId = 12;
    private const string FileName = "2602004783.xml";
    private const string BucketPath = "referencias/R-0007/factura/2602004783.xml";
    private const string SupplierTaxId = "SIS900101AB1";
    private const string DifferenceWarning =
        "Los renglones suman 3,184,137.51 y el total de la factura es 3,184,147.51: diferencia de 10.00.";

    private static readonly byte[] CfdiBytes = "<cfdi:Comprobante Folio=\"2602004783\"/>"u8.ToArray();
    private static readonly UnreadInvoiceDocumentDto Document = new(DocumentId, ReferenciaId, FileName, BucketPath);

    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly ITaxScanClient _reader = Substitute.For<ITaxScanClient>();
    private readonly FakeCloudStorage _bucket = new();
    private readonly InvoiceReadingService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private InvoiceEntity? _saved;

    public InvoiceReadingServiceTests()
    {
        _bucket.Uploaded[BucketPath] = CfdiBytes;
        _invoices.FilterActiveCodesAsync(Arg.Any<CatalogCodesDto>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<CatalogCodesDto>());   // por defecto todos los códigos están vigentes
        _invoices.AddAsync(Arg.Do<InvoiceEntity>(invoice => _saved = invoice), Arg.Any<CancellationToken>());
        _service = new InvoiceReadingService(_invoices, _reader, _bucket);
    }

    [Fact]
    public async Task ReadAsync_FacturaDeSisley_GuardaLosDatosGeneralesYLosTreceRenglones()
    {
        ReaderReturns(Sisley());

        await _service.ReadAsync(Document, _ct);

        var invoice = Saved();
        (invoice.ReferenciaId, invoice.DocumentId, invoice.InvoiceNumber).ShouldBe((ReferenciaId, (int?)DocumentId, "A2602004783"));
        (invoice.InvoiceDate, invoice.CurrencyCode, invoice.IncotermCode).ShouldBe((new DateOnly(2026, 2, 10), "USD", "FOB"));
        (invoice.ValueInCurrency, invoice.ReadSource, invoice.IsConfirmed).ShouldBe((166_320.40m, "XML", false));
        invoice.Lines.Count.ShouldBe(13);
        invoice.Lines.Sum(line => line.Amount).ShouldBe(166_320.40m);
        invoice.ReadWarnings.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReadAsync_MandaAlLectorElArchivoCompletoDelBucket()
    {
        byte[]? sent = null;
        _reader.ReadInvoiceAsync(Arg.Do<Stream>(content => sent = ReadAll(content)), FileName, Arg.Any<CancellationToken>())
            .Returns(Sisley());

        await _service.ReadAsync(Document, _ct);

        sent.ShouldBe(CfdiBytes);
    }

    [Fact]
    public async Task ReadAsync_AvisoDeDiferenciaDelLector_SeGuardaConLaFactura()
    {
        ReaderReturns(Sisley() with { Warnings = [DifferenceWarning] });

        await _service.ReadAsync(Document, _ct);

        Saved().ReadWarnings.ShouldBe([DifferenceWarning]);
    }

    [Fact]
    public async Task ReadAsync_RenglonesQueNoSumanElTotal_GuardaElAvisoConLaDiferencia()
    {
        var reading = Sisley(lineCount: 2);
        ReaderReturns(reading with
        {
            Total = 3_184_147.51m,
            Lines = [reading.Lines[0] with { Amount = 3_000_000.00m }, reading.Lines[1] with { Amount = 184_137.51m }]
        });

        await _service.ReadAsync(Document, _ct);

        Saved().ReadWarnings.ShouldBe([DifferenceWarning]);
    }

    [Fact]
    public async Task ReadAsync_UnidadAduanaConCeroALaIzquierda_SeGuardaConLaClaveDelApendice7()
    {
        ReaderReturns(Sisley());

        await _service.ReadAsync(Document, _ct);

        Saved().Lines.ShouldAllBe(line => line.UnitCode == "6");
    }

    [Fact]
    public async Task ReadAsync_CodigosQueNoEstanVigentesEnSuCatalogo_QuedanVaciosConAviso()
    {
        ReaderReturns(Sisley(lineCount: 2));
        _invoices.FilterActiveCodesAsync(Arg.Any<CatalogCodesDto>(), Arg.Any<CancellationToken>())
            .Returns(new CatalogCodesDto(new HashSet<string>(), new HashSet<string>(), new HashSet<string>(), new HashSet<string>()));

        await _service.ReadAsync(Document, _ct);

        var invoice = Saved();
        (invoice.CurrencyCode, invoice.IncotermCode, invoice.Supplier!.CountryCode).ShouldBe((null, null, null));
        invoice.Lines.ShouldAllBe(line => line.UnitCode == null);
        invoice.ReadWarnings.ShouldBe(
        [
            "No se guardó el país del proveedor «MEX»: no está vigente en el catálogo de países (Apéndice 4).",
            "No se guardó la moneda «USD»: no está vigente en el catálogo de monedas (Apéndice 5).",
            "No se guardó el incoterm «FOB»: no está vigente en el catálogo de incoterms (Apéndice 14).",
            "No se guardó la unidad «6»: no está vigente en el catálogo de unidades de medida (Apéndice 7). Renglones: 1, 2."
        ]);
    }

    [Fact]
    public async Task ReadAsync_ProveedorConIdFiscalYaRegistrado_SeReusaSinCrearOtro()
    {
        ReaderReturns(Sisley());
        _invoices.FindSupplierIdByTaxIdAsync(SupplierTaxId, Arg.Any<CancellationToken>()).Returns(ExistingSupplierId);

        await _service.ReadAsync(Document, _ct);

        (Saved().SupplierId, Saved().Supplier).ShouldBe(((int?)ExistingSupplierId, null));
    }

    [Fact]
    public async Task ReadAsync_ProveedorNuevo_SeCreaConLaFactura()
    {
        ReaderReturns(Sisley());

        await _service.ReadAsync(Document, _ct);

        var supplier = Saved().Supplier.ShouldNotBeNull();
        (supplier.Name, supplier.TaxId, supplier.CountryCode).ShouldBe(("SISLEY MEXICO SA DE CV", SupplierTaxId, "MEX"));
    }

    [Fact]
    public async Task ReadAsync_SinProveedor_LaFacturaSeGuardaSinProveedor()
    {
        ReaderReturns(Sisley() with { Supplier = null });

        await _service.ReadAsync(Document, _ct);

        (Saved().SupplierId, Saved().Supplier).ShouldBe(((int?)null, null));
    }

    [Fact]
    public async Task ReadAsync_DescripcionMasLargaQueLaColumna_SeRecortaConAviso()
    {
        var reading = Sisley(lineCount: 1);
        var longDescription = new string('x', InvoiceReadingRule.MaxDescriptionLength + 1);   // límite + 1
        ReaderReturns(reading with { Lines = [reading.Lines[0] with { Description = longDescription }] });

        await _service.ReadAsync(Document, _ct);

        Saved().Lines.Single().Description!.Length.ShouldBe(InvoiceReadingRule.MaxDescriptionLength);
        Saved().ReadWarnings.ShouldBe(["Se recortó la descripción a 300 caracteres. Renglones: 1."]);
    }

    [Fact]
    public async Task ReadAsync_SeguridadPorDato_SeGuardaEnLaFacturaYEnCadaRenglon()
    {
        var reading = Sisley(lineCount: 1);
        ReaderReturns(reading with
        {
            FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70m, [InvoiceReadField.Total] = 100m },
            Lines = [reading.Lines[0] with { FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m } }]
        });

        await _service.ReadAsync(Document, _ct);

        Saved().FieldConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70m, [InvoiceReadField.Total] = 100m });
        Saved().Lines.Single().FieldConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m });
    }

    [Fact]
    public async Task ReadAsync_SeguridadFueraDe0A100_SeDescarta()
    {
        ReaderReturns(Sisley(lineCount: 1) with
        {
            FieldConfidence = new Dictionary<string, decimal>
            {
                [InvoiceReadField.Incoterm] = -0.01m,
                [InvoiceReadField.Currency] = 100.01m,
                [InvoiceReadField.Total] = 0m,
                [InvoiceReadField.InvoiceDate] = 100m
            }
        });

        await _service.ReadAsync(Document, _ct);

        Saved().FieldConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.Total] = 0m, [InvoiceReadField.InvoiceDate] = 100m });
    }

    [Fact]
    public async Task ReadAsync_LectorSinSeguridadPorDato_GuardaDiccionariosVacios()
    {
        ReaderReturns(Sisley(lineCount: 1));

        await _service.ReadAsync(Document, _ct);

        Saved().FieldConfidence.ShouldBeEmpty();
        Saved().Lines.Single().FieldConfidence.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReadAsync_ElLectorFalla_NoGuardaNada()
    {
        _reader.ReadInvoiceAsync(Arg.Any<Stream>(), FileName, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The reader returned 422"));

        await Should.ThrowAsync<InvalidOperationException>(() => _service.ReadAsync(Document, _ct));

        await _invoices.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task GetPendingAsync_SoloRegresaLasFacturasQueElLectorYaSabeLeer()
    {
        _invoices.GetUnreadInvoiceDocumentsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            Document,
            Document with { DocumentId = 32, FileName = "2602004788.XML" },
            Document with { DocumentId = 33, FileName = "escaneada.pdf" },
            Document with { DocumentId = 34, FileName = "factura.xlsx" }
        ]);

        var pending = await _service.GetPendingAsync(_ct);

        pending.Select(document => document.DocumentId).ShouldBe([DocumentId, 32]);
    }

    private void ReaderReturns(InvoiceReadResultDto reading) =>
        _reader.ReadInvoiceAsync(Arg.Any<Stream>(), FileName, Arg.Any<CancellationToken>()).Returns(reading);

    private InvoiceEntity Saved() => _saved.ShouldNotBeNull();

    // 12 renglones de 12,000.00 más uno de 22,320.40 suman el total de la factura de prueba 2602004783.
    private static InvoiceReadResultDto Sisley(int lineCount = 13)
    {
        var lines = Enumerable.Range(1, lineCount)
            .Select(number => Line($"SIS-{number:000}", number == 13 ? 22_320.40m : 12_000.00m))
            .ToList();
        return new InvoiceReadResultDto(
            "XML",
            "A2602004783",
            new DateOnly(2026, 2, 10),
            "USD",
            "FOB",
            new SupplierDto("SISLEY MEXICO SA DE CV", SupplierTaxId, "Av. Vallarta 123, 44100", "MEX"),
            lineCount == 13 ? 166_320.40m : lines.Sum(line => line.Amount),
            lines,
            []);
    }

    private static InvoiceLineDto Line(string partNumber, decimal amount) =>
        new(partNumber, "Crema hidratante", 1m, "06", amount, amount, null, 100m);

    private static byte[] ReadAll(Stream content)
    {
        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }
}
