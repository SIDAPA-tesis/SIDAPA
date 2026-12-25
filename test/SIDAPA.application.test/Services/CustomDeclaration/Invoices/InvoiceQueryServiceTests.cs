using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.test.Services.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceQueryService"/> (HU-06 / SCRUM-75).</summary>
public class InvoiceQueryServiceTests
{
    private const int DocumentId = 31;
    private const string FileName = "prueba-2602004788.xml";
    private static readonly InvoiceDocumentDto Document = new(DocumentId, FileName, 7, "R-000007");

    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly IExpectedInvoiceProvider _expected = Substitute.For<IExpectedInvoiceProvider>();
    private readonly InvoiceQueryService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public InvoiceQueryServiceTests() => _service = new InvoiceQueryService(_invoices, _expected);

    [Fact]
    public async Task GetByDocumentAsync_DocumentoQueNoEsFactura_RegresaNull()
    {
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns((InvoiceDocumentDto?)null);

        (await _service.GetByDocumentAsync(DocumentId, _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task GetByDocumentAsync_TodaviaSinLeer_RegresaElDocumentoSinFactura()
    {
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(DocumentId, Arg.Any<CancellationToken>()).Returns((InvoiceEntity?)null);

        (await _service.GetByDocumentAsync(DocumentId, _ct)).ShouldBe(new ReadInvoiceDto(Document, null));
    }

    [Fact]
    public async Task GetByDocumentAsync_FacturaLeida_RegresaRenglonesEnOrdenYLaDiferenciaContraElTotal()
    {
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Invoice());

        var invoice = (await _service.GetByDocumentAsync(DocumentId, _ct)).ShouldNotBeNull().Invoice.ShouldNotBeNull();

        invoice.Lines.Select(line => (line.Number, line.PartNumber)).ShouldBe([(1, "P-1"), (2, "P-2")]);
        (invoice.LinesTotal, invoice.Difference).ShouldBe((3_184_137.51m, 10.00m));
    }

    [Fact]
    public async Task GetByDocumentAsync_DocumentoConVariasFacturas_RegresaLaPedidaYLaListaDeTodas()
    {
        const int secondInvoiceId = 91;
        DocumentInvoiceDto[] all = [new(90, "F-1", true), new(secondInvoiceId, "F-2", false)];
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(new InvoiceKey(DocumentId, secondInvoiceId), Arg.Any<CancellationToken>()).Returns(Invoice());
        _invoices.GetDocumentInvoicesAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(all);

        var read = (await _service.GetByDocumentAsync(new InvoiceKey(DocumentId, secondInvoiceId), _ct)).ShouldNotBeNull();

        read.Invoice.ShouldNotBeNull();
        read.DocumentInvoices.ShouldBe(all);
    }

    [Fact]
    public async Task GetByDocumentAsync_FacturaPedidaDeOtroDocumento_RegresaNull()
    {
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(new InvoiceKey(DocumentId, 999), Arg.Any<CancellationToken>()).Returns((InvoiceEntity?)null);

        (await _service.GetByDocumentAsync(new InvoiceKey(DocumentId, 999), _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task GetByDocumentAsync_SeguridadPorDato_SoloRegresaLaQueQuedaBajoElUmbral()
    {
        var read = Invoice();
        read.FieldConfidence = new Dictionary<string, decimal>
        {
            [InvoiceReadField.Incoterm] = 84.99m,   // umbral - 0.01
            [InvoiceReadField.Currency] = 85m,      // en el umbral no se resalta
            [InvoiceReadField.Total] = 100m
        };
        read.Lines.Single(line => line.Id == 1).FieldConfidence = new Dictionary<string, decimal>
        {
            [InvoiceReadField.UnitPrice] = 62m,
            [InvoiceReadField.Amount] = 99m
        };
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(read);

        var invoice = (await _service.GetByDocumentAsync(DocumentId, _ct)).ShouldNotBeNull().Invoice.ShouldNotBeNull();

        invoice.LowConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 84.99m });
        invoice.Lines[0].LowConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m });
        invoice.Lines[1].LowConfidence.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetByDocumentAsync_ObligatoriosVacios_LosRegresaParaSenalarlosEnPantalla()
    {
        var read = Invoice();
        (read.InvoiceNumber, read.InvoiceDate, read.IncotermCode) = ("F-1", new DateOnly(2026, 2, 12), "FOB");
        foreach (var line in read.Lines)
            (line.Quantity, line.UnitCode, line.UnitPrice) = (1m, "6", line.Amount);
        read.Lines.Single(line => line.Id == 2).UnitCode = null;
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(read);

        var invoice = (await _service.GetByDocumentAsync(DocumentId, _ct)).ShouldNotBeNull().Invoice.ShouldNotBeNull();

        invoice.MissingFields.ShouldBe([new MissingInvoiceField(null, "clave_moneda"), new MissingInvoiceField(2, "clave_unidad")]);
    }

    /// <summary>SCRUM-84.</summary>
    [Fact]
    public async Task GetByDocumentAsync_RenglonDelLayout_RegresaSuLnYLoQueSeLeUnioEnElOrdenDelArchivo()
    {
        var read = Invoice();
        var line = read.Lines.Single(l => l.Id == 1);
        line.LineNumber = 10;
        // Al revés a propósito: la BD no garantiza el orden.
        line.Identificadores =
        [
            new InvoiceLineIdentificadorEntity { Id = 2, Code = "PO" },
            new InvoiceLineIdentificadorEntity { Id = 1, Code = "TL", Complement1 = "EMU", Complement2 = "B", Complement3 = "C" }
        ];
        line.Permits =
        [
            new InvoiceLinePermitEntity { Id = 2, Code = "C2" },
            new InvoiceLinePermitEntity { Id = 1, Code = "C1", DischargeSignature = "FIRMA", PermitNumber = "P-1", ValueInUsd = 5.5m, Quantity = 2m }
        ];
        line.Series =
        [
            new InvoiceLineSeriesEntity { Id = 2, SerialNumber = "SN-2" },
            new InvoiceLineSeriesEntity { Id = 1, Brand = "HP", Model = "X", Submodel = "Y", SerialNumber = "SN-1" }
        ];
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(Document);
        _invoices.GetByDocumentIdAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(read);

        var lines = (await _service.GetByDocumentAsync(DocumentId, _ct)).ShouldNotBeNull().Invoice.ShouldNotBeNull().Lines;

        (lines[0].Number, lines[0].LayoutLineNumber).ShouldBe((1, 10));
        lines[0].Identificadores.ShouldBe(
            [new InvoiceLineIdentificadorDto("TL", "EMU", "B", "C"), new InvoiceLineIdentificadorDto("PO", null, null, null)]);
        lines[0].Permits.ShouldBe(
            [new InvoiceLinePermitDto("C1", "FIRMA", "P-1", 5.5m, 2m), new InvoiceLinePermitDto("C2", null, null, null, null)]);
        lines[0].Series.ShouldBe(
            [new InvoiceLineSeriesDto("HP", "X", "Y", "SN-1"), new InvoiceLineSeriesDto(null, null, null, "SN-2")]);
        lines[1].LayoutLineNumber.ShouldBeNull();
        lines[1].Identificadores.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAccuracyAsync_UnaLeidaYOtraNo_SoloMideLaLeida()
    {
        const string unread = "prueba-sin-leer.xml";
        _expected.GetAll().Returns([new ExpectedInvoiceDto(FileName, Invoice()), new ExpectedInvoiceDto(unread, Invoice())]);
        _invoices.GetLatestByFileNamesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, InvoiceEntity> { [FileName] = Invoice() });

        var report = await _service.GetAccuracyAsync(_ct);

        report.Select(item => (item.FileName, item.DocumentId)).ShouldBe([(FileName, (int?)DocumentId), (unread, null)]);
        report[0].Accuracy.ShouldNotBeNull().Mismatches.ShouldBeEmpty();
        report[1].Accuracy.ShouldBeNull();
    }

    private static InvoiceEntity Invoice() => new()
    {
        DocumentId = DocumentId,
        ReadSource = "XML",
        ValueInCurrency = 3_184_147.51m,
        // Al revés a propósito: la BD no garantiza el orden de los renglones.
        Lines = new List<InvoiceLineEntity>
        {
            new() { Id = 2, PartNumber = "P-2", Amount = 184_137.51m },
            new() { Id = 1, PartNumber = "P-1", Amount = 3_000_000m }
        }
    };
}
