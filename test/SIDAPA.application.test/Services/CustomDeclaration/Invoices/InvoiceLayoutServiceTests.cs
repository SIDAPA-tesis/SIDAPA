using NSubstitute.ExceptionExtensions;
using SIDAPA.application.DTOs.Core.Documents;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.application.test.Fakes;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CoreException;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.test.Services.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceLayoutService"/>: del layout de Excel a facturas de la referencia (HU-08 / SCRUM-82).</summary>
public class InvoiceLayoutServiceTests
{
    private const int ReferenciaId = 7;
    private const int UserId = 4;
    private const int SavedDocumentId = 31;
    private const int ExistingSupplierId = 12;
    private const string FileName = "layout.xlsx";
    private const string BucketPath = "referencias/R-0007/factura/layout.xlsx";

    private static readonly byte[] FileBytes = "PK-layout"u8.ToArray();

    private readonly IInvoiceLayoutRepository _layouts = Substitute.For<IInvoiceLayoutRepository>();
    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly FakeReferenciaRepository _referencias = new();
    private readonly IDocumentService _documents = Substitute.For<IDocumentService>();
    private readonly IDocumentFileValidator _validator = Substitute.For<IDocumentFileValidator>();
    private readonly ITaxScanClient _reader = Substitute.For<ITaxScanClient>();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly InvoiceLayoutService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private DocumentEntity? _document;
    private IReadOnlyList<InvoiceEntity> _saved = [];
    private IReadOnlyList<SkippedLayoutRowEntity> _skipped = [];

    public InvoiceLayoutServiceTests()
    {
        _referencias.Seed(new ReferenciaEntity { Id = ReferenciaId, StatusId = (short)ReferenciaStatusEnum.EXPEDIENTE_COMPLETO });
        GivenLoadedInvoices();
        GivenActiveCodes(requested => requested);
        _documents.StoreFileAsync(Arg.Any<UploadDocumentDto>(), Arg.Any<CancellationToken>())
            .Returns(new StoredFileDto(BucketPath, FileName, FileBytes.Length, new DateTime(2026, 11, 23, 15, 30, 0)));
        _layouts.AddAsync(Arg.Any<DocumentEntity>(), Arg.Any<IReadOnlyList<InvoiceEntity>>(),
            Arg.Any<IReadOnlyList<SkippedLayoutRowEntity>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _document = call.Arg<DocumentEntity>();
            _document.Id = SavedDocumentId;
            _saved = call.Arg<IReadOnlyList<InvoiceEntity>>();
            _skipped = call.Arg<IReadOnlyList<SkippedLayoutRowEntity>>();
            return Task.CompletedTask;
        });
        _layouts.GetLoadAsync(SavedDocumentId, Arg.Any<CancellationToken>())
            .Returns(new InvoiceLayoutLoadDto(new InvoiceDocumentDto(SavedDocumentId, FileName, ReferenciaId, "R-0007"), [], []));
        _service = new InvoiceLayoutService(_layouts, _invoices, _referencias, _documents, _validator, _reader, _unitOfWork,
            new FixedTimeProvider());
    }

    [Fact]
    public async Task LoadAsync_LayoutCompleto_GuardaLosDatosDeLaFacturaYDeSusRenglones()
    {
        ReaderReturns(Invoice("F-1", Line(1), Line(2)) with { Freight = 10m, ValuationMethod = "1", BillingCountry = "FRA" });

        (await _service.LoadAsync(Upload(), _ct)).Document.DocumentId.ShouldBe(SavedDocumentId);

        var invoice = _saved.ShouldHaveSingleItem();
        (invoice.ReferenciaId, invoice.InvoiceNumber, invoice.ReadSource, invoice.IsConfirmed).ShouldBe((ReferenciaId, "F-1", "Excel", false));
        (invoice.InvoiceDate, invoice.CurrencyCode, invoice.IncotermCode, invoice.ValueInCurrency)
            .ShouldBe((new DateOnly(2026, 2, 10), "MXP", "FCA", 200m));
        (invoice.Freight, invoice.ValuationMethodCode, invoice.BillingCountryCode).ShouldBe((10m, "1", "FRA"));
        invoice.ReadWarnings.ShouldBeEmpty();
        invoice.Lines.Select(line => line.LineNumber).ShouldBe([1, 2]);
        var line = invoice.Lines.First();
        (line.PartNumber, line.Fraccion, line.Nico, line.UnitCode, line.OriginCountryCode).ShouldBe(("P-1", "33049999", "00", "6", "FRA"));
        (line.Quantity, line.UnitPrice, line.Amount).ShouldBe((2m, 50m, 100m));
        (_unitOfWork.Committed, _unitOfWork.RolledBack).ShouldBe((1, 0));
    }

    [Fact]
    public async Task LoadAsync_GuardaElArchivoComoFacturaDelExpediente()
    {
        ReaderReturns(Invoice("F-1", Line(1)));

        await _service.LoadAsync(Upload(), _ct);

        var document = _document.ShouldNotBeNull();
        (document.ReferenciaId, document.BucketPath, document.FileName, document.UploadedByUserId).ShouldBe((ReferenciaId, BucketPath, FileName, UserId));
        document.DocumentTypeId.ShouldBe((short)DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR);
        document.Status.ShouldBe(nameof(DocumentStatusEnum.RECIBIDO));
    }

    [Fact]
    public async Task LoadAsync_ElLectorCierraSuStream_ElArchivoCompletoSeSubeAlBucket()
    {
        byte[]? stored = null;
        _reader.ReadLayoutAsync(Arg.Any<Stream>(), FileName, Arg.Any<CancellationToken>()).Returns(call =>
        {
            call.Arg<Stream>().Dispose();   // así lo deja HttpClient
            return new LayoutReadResultDto([Invoice("F-1", Line(1))], [], []);
        });
        _documents.StoreFileAsync(Arg.Do<UploadDocumentDto>(upload => stored = ReadAll(upload.Content)), Arg.Any<CancellationToken>())
            .Returns(new StoredFileDto(BucketPath, FileName, FileBytes.Length, new DateTime(2026, 11, 23)));

        await _service.LoadAsync(Upload(), _ct);

        stored.ShouldBe(FileBytes);
    }

    [Fact]
    public async Task LoadAsync_IdentificadoresPermisosYSeries_SeGuardanEnSuRenglon()
    {
        ReaderReturns(Invoice("F-1", Line(1), Line(2) with
        {
            Identificadores = [new LayoutIdentificadorDto("TL", "EMU", null, null)],
            Permits = [new LayoutPermitDto("C1", "FIRMA", "P-123", 5.5m, 2m)],
            Series = [new LayoutSeriesDto("HP", "X", "Y", "SN-1")]
        }));

        await _service.LoadAsync(Upload(), _ct);

        var lines = _saved.Single().Lines.ToList();
        (lines[0].Identificadores.Count, lines[0].Permits.Count, lines[0].Series.Count).ShouldBe((0, 0, 0));
        var identificador = lines[1].Identificadores.ShouldHaveSingleItem();
        (identificador.Code, identificador.Complement1).ShouldBe(("TL", "EMU"));
        var permit = lines[1].Permits.ShouldHaveSingleItem();
        (permit.Code, permit.DischargeSignature, permit.PermitNumber, permit.ValueInUsd, permit.Quantity).ShouldBe(("C1", "FIRMA", "P-123", 5.5m, 2m));
        var series = lines[1].Series.ShouldHaveSingleItem();
        (series.Brand, series.Model, series.Submodel, series.SerialNumber).ShouldBe(("HP", "X", "Y", "SN-1"));
    }

    [Fact]
    public async Task LoadAsync_FilasQueElLectorNoCargo_SeGuardanConSuMotivo()
    {
        ReaderReturns(new LayoutReadResultDto([Invoice("F-1", Line(1))],
        [
            new LayoutSkippedRowDto("Datos", 5, null, "3", "Falta el número de factura."),
            new LayoutSkippedRowDto("Datos", 6, "F-1", null, "Falta el número de renglón (LN).")
        ], []));

        await _service.LoadAsync(Upload(), _ct);

        _skipped.Select(row => (row.Sheet, row.RowNumber, row.InvoiceNumber, row.LineNumber, row.Reason)).ShouldBe(
        [
            ("Datos", 5, null, "3", "Falta el número de factura."),
            ("Datos", 6, "F-1", null, "Falta el número de renglón (LN).")
        ]);
    }

    [Fact]
    public async Task LoadAsync_MotivoMasLargoQueLaColumna_LoRecortaEnVezDeFallar()
    {
        ReaderReturns(new LayoutReadResultDto([Invoice("F-1", Line(1))],
            [new LayoutSkippedRowDto("Datos", 5, new string('9', 41), null, new string('x', InvoiceLayoutRule.MaxReasonLength + 1))], []));

        await _service.LoadAsync(Upload(), _ct);

        var row = _skipped.ShouldHaveSingleItem();
        (row.Reason.Length, row.InvoiceNumber!.Length).ShouldBe((InvoiceLayoutRule.MaxReasonLength, InvoiceReadingRule.MaxInvoiceNumberLength));
    }

    [Fact]
    public async Task LoadAsync_CeldasVacias_TomaElValorPorOmisionDelLayoutYLoAvisa()
    {
        ReaderReturns(Invoice("F-1", Line(1), Line(2)) with
        {
            InvoiceDate = null, Currency = null, Incoterm = null, BillingCountry = null, Total = null,
            BlankFields = ["invoice_date", "currency", "incoterm", "billing_country", "total"]
        });

        await _service.LoadAsync(Upload(), _ct);

        var invoice = _saved.Single();
        (invoice.CurrencyCode, invoice.IncotermCode, invoice.BillingCountryCode, invoice.ValueInCurrency).ShouldBe(("USD", "DAP", "USA", 200m));
        invoice.InvoiceDate.ShouldBe(DateOnly.FromDateTime(new FixedTimeProvider().GetLocalNow().DateTime));
        invoice.ReadWarnings.ShouldBe(
        [
            "El layout no trae la fecha de la factura: se tomó la fecha en que se subió el archivo.",
            "El layout no trae la moneda: se tomó USD, su valor por omisión.",
            "El layout no trae el incoterm: se tomó DAP, su valor por omisión.",
            "El layout no trae el país de facturación: se tomó USA, su valor por omisión.",
            "El layout no trae el total de la factura: se tomó la suma de sus renglones."
        ]);
    }

    [Fact]
    public async Task LoadAsync_DatoIlegible_SeQuedaVacioYNoTomaElValorPorOmision()
    {
        const string warning = "No se guardó la fecha de la factura «ayer»: no es una fecha.";
        ReaderReturns(Invoice("F-1", Line(1)) with { InvoiceDate = null, Total = 100m, Warnings = [warning] });

        await _service.LoadAsync(Upload(), _ct);

        _saved.Single().InvoiceDate.ShouldBeNull();
        _saved.Single().ReadWarnings.ShouldBe([warning]);
    }

    [Fact]
    public async Task LoadAsync_SinTotalYConUnImporteVacio_NoInventaElTotal()
    {
        ReaderReturns(Invoice("F-1", Line(1), Line(2) with { Amount = null }) with { Total = null, BlankFields = ["total"] });

        await _service.LoadAsync(Upload(), _ct);

        _saved.Single().ValueInCurrency.ShouldBeNull();
        _saved.Single().ReadWarnings.ShouldContain("No se encontró el total de la factura.");
    }

    [Fact]
    public async Task LoadAsync_ClavesFueraDeCatalogo_SeQuedanVaciasYElAvisoDiceQueRenglones()
    {
        GivenActiveCodes(requested => requested with { Countries = requested.Countries.Except(["ITA"]).ToHashSet() });
        ReaderReturns(Invoice("F-1", Line(1), Line(2) with { OriginCountry = "ITA" }, Line(3) with { OriginCountry = "ITA" }) with { Total = 300m });

        await _service.LoadAsync(Upload(), _ct);

        var invoice = _saved.Single();
        invoice.Lines.Select(line => line.OriginCountryCode).ShouldBe(["FRA", null, null]);
        invoice.ReadWarnings.ShouldBe(
            ["No se guardó el país de origen «ITA»: no está vigente en el catálogo de países (Apéndice 4). Renglones: 2, 3."]);
    }

    [Fact]
    public async Task LoadAsync_LosRenglonesNoSumanElTotal_AvisaLaDiferencia()
    {
        ReaderReturns(Invoice("F-1", Line(1)) with { Total = 110m });

        await _service.LoadAsync(Upload(), _ct);

        _saved.Single().ReadWarnings.ShouldHaveSingleItem().ShouldContain("diferencia de 10.00");
    }

    [Fact]
    public async Task LoadAsync_CantidadQueNoCabeEnLaColumna_LaDejaVaciaConAviso()
    {
        ReaderReturns(Invoice("F-1",
            Line(1) with { Quantity = InvoiceLineRule.MaxQuantity },   // en el límite sí cabe
            Line(2) with { Quantity = InvoiceLineRule.MaxQuantity + 1 }));

        await _service.LoadAsync(Upload(), _ct);

        _saved.Single().Lines.Select(line => line.Quantity).ShouldBe([InvoiceLineRule.MaxQuantity, null]);
        _saved.Single().ReadWarnings.ShouldBe(["No se guardó la cantidad: el número es demasiado grande. Renglones: 2."]);
    }

    [Fact]
    public async Task LoadAsync_VariasFacturasDelMismoProveedorNuevo_CreaUnoSolo()
    {
        ReaderReturns(Invoice("F-1", Line(1)), Invoice("F-2", Line(1)) with { SupplierName = "sisley " });

        await _service.LoadAsync(Upload(), _ct);

        _saved[0].Supplier.ShouldNotBeNull().Name.ShouldBe("SISLEY");
        _saved[1].Supplier.ShouldBeSameAs(_saved[0].Supplier);
    }

    [Fact]
    public async Task LoadAsync_ProveedorQueYaExiste_LoLigaSinCrearOtro()
    {
        _layouts.FindSupplierIdByNameAsync("SISLEY", Arg.Any<CancellationToken>()).Returns(ExistingSupplierId);
        ReaderReturns(Invoice("F-1", Line(1)));

        await _service.LoadAsync(Upload(), _ct);

        (_saved.Single().SupplierId, _saved.Single().Supplier).ShouldBe((ExistingSupplierId, null));
    }

    [Fact]
    public async Task LoadAsync_FacturaQueYaEstabaEnLaReferencia_SoloCargaLasNuevasYLoDice()
    {
        GivenLoadedInvoices("F-1");
        ReaderReturns(Invoice("F-1", Line(1), Line(2)), Invoice("F-2", Line(1)));

        await _service.LoadAsync(Upload(), _ct);

        _saved.ShouldHaveSingleItem().InvoiceNumber.ShouldBe("F-2");
        var row = _skipped.ShouldHaveSingleItem();
        (row.Sheet, row.RowNumber, row.InvoiceNumber).ShouldBe(("Facturas", 2, "F-1"));
        row.Reason.ShouldContain("ya está cargada");
    }

    [Fact]
    public async Task LoadAsync_ElMismoArchivoOtraVez_NoGuardaNadaYBorraElArchivoSubido()
    {
        GivenLoadedInvoices("F-1");
        ReaderReturns(Invoice("F-1", Line(1)));

        await Should.ThrowAsync<InvoiceLayoutAlreadyLoadedException>(() => _service.LoadAsync(Upload(), _ct));

        _document.ShouldBeNull();
        (_unitOfWork.Committed, _unitOfWork.RolledBack).ShouldBe((0, 1));
        await _documents.Received(1).DeleteFileQuietlyAsync(BucketPath);
    }

    [Fact]
    public async Task LoadAsync_FallaAlGuardar_DeshaceYBorraElArchivoSubido()
    {
        ReaderReturns(Invoice("F-1", Line(1)));
        _layouts.AddAsync(Arg.Any<DocumentEntity>(), Arg.Any<IReadOnlyList<InvoiceEntity>>(),
                Arg.Any<IReadOnlyList<SkippedLayoutRowEntity>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("base caída"));

        await Should.ThrowAsync<InvalidOperationException>(() => _service.LoadAsync(Upload(), _ct));

        (_unitOfWork.Committed, _unitOfWork.RolledBack).ShouldBe((0, 1));
        await _documents.Received(1).DeleteFileQuietlyAsync(BucketPath);
    }

    [Fact]
    public async Task LoadAsync_ConfirmanLasFacturasMientrasSeLee_NoCarga()
    {
        _reader.ReadLayoutAsync(Arg.Any<Stream>(), FileName, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _referencias.Seed(new ReferenciaEntity { Id = ReferenciaId, StatusId = (short)ReferenciaStatusEnum.FACTURA_CONFIRMADA });
            return new LayoutReadResultDto([Invoice("F-1", Line(1))], [], []);
        });

        await Should.ThrowAsync<ReferenciaNotOpenToInvoicesException>(() => _service.LoadAsync(Upload(), _ct));

        _document.ShouldBeNull();
        await _documents.Received(1).DeleteFileQuietlyAsync(BucketPath);
    }

    [Fact]
    public async Task LoadAsync_NoEsExcel_LoRechazaSinLeerlo()
    {
        await Should.ThrowAsync<InvoiceLayoutNotExcelException>(() => _service.LoadAsync(Upload() with { FileName = "layout.pdf" }, _ct));

        await ShouldHaveTouchedNothingAsync();
        _reader.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task LoadAsync_ReferenciaInexistente_LoRechazaSinLeerlo()
    {
        await Should.ThrowAsync<ReferenciaNotFoundException>(() => _service.LoadAsync(Upload() with { ReferenciaId = 999 }, _ct));

        await ShouldHaveTouchedNothingAsync();
        _reader.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task LoadAsync_ReferenciaConFacturasConfirmadas_LoRechazaSinLeerlo()
    {
        _referencias.Seed(new ReferenciaEntity { Id = ReferenciaId, StatusId = (short)ReferenciaStatusEnum.FACTURA_CONFIRMADA });

        await Should.ThrowAsync<ReferenciaNotOpenToInvoicesException>(() => _service.LoadAsync(Upload(), _ct));

        await ShouldHaveTouchedNothingAsync();
        _reader.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task LoadAsync_ArchivoQueNoPasaLaValidacion_NoLlegaAlLector()
    {
        _validator.ValidateAsync(FileName, Arg.Any<long>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvoiceLayoutUnreadableException("contenido falso"));

        await Should.ThrowAsync<InvoiceLayoutUnreadableException>(() => _service.LoadAsync(Upload(), _ct));

        await ShouldHaveTouchedNothingAsync();
        _reader.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task LoadAsync_ElLectorNoResponde_NoGuardaElArchivo()
    {
        _reader.ReadLayoutAsync(Arg.Any<Stream>(), FileName, Arg.Any<CancellationToken>()).ThrowsAsync(new InvoiceReaderUnavailableException());

        await Should.ThrowAsync<InvoiceReaderUnavailableException>(() => _service.LoadAsync(Upload(), _ct));

        await ShouldHaveTouchedNothingAsync();
    }

    [Fact]
    public async Task LoadAsync_SinFacturas_LoRechazaSinGuardarElArchivo()
    {
        ReaderReturns(new LayoutReadResultDto([], [new LayoutSkippedRowDto("Facturas", 2, null, null, "Falta el número de factura.")], []));

        await Should.ThrowAsync<InvoiceLayoutEmptyException>(() => _service.LoadAsync(Upload(), _ct));

        await ShouldHaveTouchedNothingAsync();
    }

    private async Task ShouldHaveTouchedNothingAsync()
    {
        _document.ShouldBeNull();
        _unitOfWork.Begun.ShouldBe(0);
        await _documents.DidNotReceiveWithAnyArgs().StoreFileAsync(default!, default);
    }

    private void ReaderReturns(params LayoutInvoiceDto[] invoices) => ReaderReturns(new LayoutReadResultDto(invoices, [], []));

    private void ReaderReturns(LayoutReadResultDto reading) =>
        _reader.ReadLayoutAsync(Arg.Any<Stream>(), FileName, Arg.Any<CancellationToken>()).Returns(reading);

    private void GivenLoadedInvoices(params string[] numbers) =>
        _layouts.GetInvoiceNumbersAsync(ReferenciaId, Arg.Any<CancellationToken>()).Returns(numbers.ToHashSet());

    private void GivenActiveCodes(Func<CatalogCodesDto, CatalogCodesDto> active) =>
        _invoices.FilterActiveCodesAsync(Arg.Any<CatalogCodesDto>(), Arg.Any<CancellationToken>())
            .Returns(call => active(call.Arg<CatalogCodesDto>()));

    private static LoadInvoiceLayoutDto Upload() => new(ReferenciaId, FileName, FileBytes.Length, new MemoryStream(FileBytes), UserId);

    // Cada renglón de Line() vale 100.
    private static LayoutInvoiceDto Invoice(string number, params LayoutLineDto[] lines) => new(
        2, number, new DateOnly(2026, 2, 10), "SISLEY", 100m * lines.Length, null, null, null, null, "FCA", "1", "MXP", "FRA",
        lines, [], []);

    private static LayoutLineDto Line(int number) => new(
        number, $"P-{number}", "3304999900", "Cream", "Crema", "FRA", true, "6", 2m, 50m, null, 100m, [], [], []);

    private static byte[] ReadAll(Stream content)
    {
        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }
}
