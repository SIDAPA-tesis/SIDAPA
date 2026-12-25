using Microsoft.EntityFrameworkCore;
using Npgsql;
using SIDAPA.application.DTOs.Core.Documents;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.infraestructure.ApiClients;
using SIDAPA.infraestructure.Persistence;
using SIDAPA.infraestructure.Repositories;
using SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.Repositories.CustomDeclaration.Invoices;

/// <summary>
/// Carga del layout de Excel contra PostgreSQL real (HU-08 / SCRUM-82): lo que guarda <see cref="InvoiceLayoutRepository"/> y
/// cómo se comporta un documento con varias facturas. Leer el Excel se prueba en sidapa-reader; aquí el lector se sustituye.
/// </summary>
[Collection(PostgresCollection.Name)]
public class InvoiceLayoutRepositoryTests(PostgresFixture db, ITestOutputHelper output)
{
    // Los renglones por factura del layout de los anexos: 7 facturas, 410 renglones.
    private static readonly int[] LineCounts = [13, 13, 73, 149, 108, 48, 6];

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task LoadAsync_LayoutDeLosAnexos_CreaSieteFacturasConCuatrocientosDiezRenglones()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var skipped = new LayoutSkippedRowDto("Datos", 412, null, "3", "Falta el número de factura.");

        InvoiceLayoutLoadDto load;
        await using (var context = db.CreateContext())
            load = await Service(context, new LayoutReadResultDto(Layout(), [skipped], [])).LoadAsync(Upload(referenciaId, userId), _ct);

        (load.Invoices.Count, load.LineCount).ShouldBe((7, 410));
        load.Invoices.Select(invoice => invoice.LineCount).ShouldBe(LineCounts);
        load.SkippedRows.ShouldBe([new SkippedLayoutRowDto("Datos", 412, null, "3", "Falta el número de factura.")]);
        await using var verify = db.CreateContext();
        (await verify.InvoiceLines.CountAsync(line => line.Invoice.ReferenciaId == referenciaId, _ct)).ShouldBe(410);
        // Un solo proveedor para las 7 facturas.
        (await verify.Invoices.Where(i => i.ReferenciaId == referenciaId).Select(i => i.SupplierId).Distinct().ToListAsync(_ct))
            .ShouldHaveSingleItem().ShouldNotBeNull();
    }

    /// <summary>
    /// Aceptación de SCRUM-82 con el archivo de los anexos y sidapa-reader REAL. Ese archivo trae datos de un cliente y no
    /// está en el repo: se omite sin <c>SIDAPA_READER_URL</c> y <c>SIDAPA_LAYOUT_FILE</c> (ruta de una copia).
    /// </summary>
    [Fact]
    public async Task LoadAsync_ArchivoYLectorReales_CreaSieteFacturasConCuatrocientosDiezRenglones()
    {
        var readerUrl = Environment.GetEnvironmentVariable("SIDAPA_READER_URL");
        var layoutFile = Environment.GetEnvironmentVariable("SIDAPA_LAYOUT_FILE");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(readerUrl) || string.IsNullOrWhiteSpace(layoutFile),
            "Define SIDAPA_READER_URL y SIDAPA_LAYOUT_FILE para cargar el layout real.");
        var (referenciaId, userId) = await ReferenciaAsync();
        var content = new MemoryStream(await File.ReadAllBytesAsync(layoutFile!, _ct));
        using var http = new HttpClient { BaseAddress = new Uri(readerUrl!.TrimEnd('/') + "/") };

        await using var context = db.CreateContext();
        var load = await Service(context, new TaxScanClient(http))
            .LoadAsync(new LoadInvoiceLayoutDto(referenciaId, Path.GetFileName(layoutFile!), content.Length, content, userId), _ct);

        foreach (var invoice in load.Invoices)
            output.WriteLine($"{invoice.LineCount} renglones, avisos: {string.Join(" | ", invoice.Warnings)}");
        foreach (var row in load.SkippedRows)
            output.WriteLine($"{row.Sheet} fila {row.RowNumber}: {row.Reason}");
        (load.Invoices.Count, load.LineCount).ShouldBe((7, 410));
        load.Invoices.Select(invoice => invoice.LineCount).ShouldBe(LineCounts);
        // El archivo trae la hoja Identificadores vacía y, en Permisos y Series, solo filas de ejemplo de facturas que no existen.
        load.Invoices.ShouldAllBe(invoice => invoice.IdentificadorCount + invoice.PermitCount + invoice.SeriesCount == 0);
        load.SkippedRows.Select(row => (row.Sheet, row.RowNumber)).ShouldBe(
            [("Permisos", 2), ("Permisos", 3), ("Permisos", 4), ("Series", 2), ("Series", 3)]);
        load.SkippedRows.ShouldAllBe(row => row.Reason.EndsWith("no está en la hoja Facturas."));
    }

    /// <summary>SCRUM-84: el LN se repite entre facturas y puede tener huecos; solo factura + LN identifica al renglón.</summary>
    [Fact]
    public async Task LoadAsync_IdentificadoresPermisosYSeries_QuedanEnElRenglonDeSuFacturaYSuLn()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var layout = Layout();
        var (first, second) = (layout[0], layout[1]);
        LayoutInvoiceDto[] invoices =
        [
            first with
            {
                Lines =
                [
                    first.Lines[0] with
                    {
                        Identificadores = [new LayoutIdentificadorDto("TL", "EMU", null, null), new LayoutIdentificadorDto("PO", null, null, null)]
                    },
                    first.Lines[1] with
                    {
                        LineNumber = 10,
                        Permits = [new LayoutPermitDto("C1", "FIRMA", "P-1", 5.5m, 2m)],
                        Series = [new LayoutSeriesDto("HP", "X", "Y", "SN-1"), new LayoutSeriesDto("HP", "X", "Y", "SN-2")]
                    }
                ]
            },
            second with { Lines = [second.Lines[0] with { Series = [new LayoutSeriesDto("CISCO", null, null, "SN-3")] }] }
        ];

        InvoiceLayoutLoadDto load;
        await using (var context = db.CreateContext())
            load = await Service(context, new LayoutReadResultDto(invoices, [], [])).LoadAsync(Upload(referenciaId, userId), _ct);

        load.Invoices.Select(invoice => (invoice.LineCount, invoice.IdentificadorCount, invoice.PermitCount, invoice.SeriesCount))
            .ShouldBe([(2, 2, 1, 2), (1, 0, 0, 1)]);
        var lines = await SavedLinesAsync(load, invoiceIndex: 0);
        lines.Select(line => line.LineNumber).ShouldBe([1, 10]);
        lines[0].Identificadores.OrderBy(item => item.Id).Select(item => (item.Code, item.Complement1)).ShouldBe([("TL", "EMU"), ("PO", null)]);
        (lines[0].Permits.Count, lines[0].Series.Count, lines[1].Identificadores.Count).ShouldBe((0, 0, 0));
        lines[1].Permits.ShouldHaveSingleItem().PermitNumber.ShouldBe("P-1");
        lines[1].Series.OrderBy(item => item.Id).Select(item => item.SerialNumber).ShouldBe(["SN-1", "SN-2"]);
        (await SavedLinesAsync(load, invoiceIndex: 1)).ShouldHaveSingleItem().Series.ShouldHaveSingleItem().SerialNumber.ShouldBe("SN-3");
    }

    [Fact]
    public async Task LoadAsync_DosVecesElMismoArchivo_LaSegundaNoDuplicaNada()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var reading = new LayoutReadResultDto(Layout(), [], []);
        await using (var context = db.CreateContext())
            await Service(context, reading).LoadAsync(Upload(referenciaId, userId), _ct);

        await using (var context = db.CreateContext())
            await Should.ThrowAsync<InvoiceLayoutAlreadyLoadedException>(() =>
                Service(context, reading).LoadAsync(Upload(referenciaId, userId), _ct));

        await using var verify = db.CreateContext();
        (await verify.Invoices.CountAsync(i => i.ReferenciaId == referenciaId, _ct)).ShouldBe(7);
        (await verify.Documents.CountAsync(d => d.ReferenciaId == referenciaId, _ct)).ShouldBe(1);
    }

    [Fact]
    public async Task AddAsync_DatosDeLasCincoHojas_SeGuardanEnSuRenglon()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var invoice = Invoice(referenciaId, "F-1");
        invoice.Freight = 1200.50m;
        invoice.ValuationMethodCode = "1";
        invoice.BillingCountryCode = "FRA";
        invoice.Lines.Add(new InvoiceLineEntity
        {
            LineNumber = 10,
            Fraccion = "33049999",
            Nico = "00",
            AppliesTradeAgreement = true,
            DescriptionEs = "Crema",
            Identificadores = [new InvoiceLineIdentificadorEntity { Code = "TL", Complement1 = "EMU" }],
            Permits = [new InvoiceLinePermitEntity { Code = "C1", PermitNumber = "123", ValueInUsd = 5.50m, Quantity = 2.125m }],
            Series = [new InvoiceLineSeriesEntity { Brand = "HP", SerialNumber = "SN-1" }]
        });

        var documentId = await AddAsync(referenciaId, userId, invoice);

        await using var verify = db.CreateContext();
        var saved = await verify.Invoices
            .Include(i => i.Lines).ThenInclude(line => line.Identificadores)
            .Include(i => i.Lines).ThenInclude(line => line.Permits)
            .Include(i => i.Lines).ThenInclude(line => line.Series)
            .SingleAsync(i => i.DocumentId == documentId, _ct);
        (saved.Freight, saved.ValuationMethodCode, saved.BillingCountryCode).ShouldBe((1200.50m, "1", "FRA"));
        var line = saved.Lines.ShouldHaveSingleItem();
        (line.LineNumber, line.Fraccion, line.Nico, line.AppliesTradeAgreement, line.DescriptionEs).ShouldBe((10, "33049999", "00", true, "Crema"));
        line.Identificadores.ShouldHaveSingleItem().Complement1.ShouldBe("EMU");
        line.Permits.ShouldHaveSingleItem().Quantity.ShouldBe(2.125m);
        line.Series.ShouldHaveSingleItem().SerialNumber.ShouldBe("SN-1");
    }

    [Fact]
    public async Task AddAsync_LnRepetidoEnLaMismaFactura_LaBaseLoRechazaSinGuardarNada()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var invoice = Invoice(referenciaId, "F-1");
        invoice.Lines.Add(new InvoiceLineEntity { LineNumber = 10 });
        invoice.Lines.Add(new InvoiceLineEntity { LineNumber = 10 });

        var error = await Should.ThrowAsync<DbUpdateException>(() => AddAsync(referenciaId, userId, invoice));

        error.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe("uq_ope_renglon_factura_1");
        await using var verify = db.CreateContext();
        (await verify.Invoices.AnyAsync(i => i.ReferenciaId == referenciaId, _ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task AddAsync_MismoLnEnOtraFacturaORenglonesSinLn_SiSeGuardan()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var first = Invoice(referenciaId, "F-1");
        first.Lines.Add(new InvoiceLineEntity { LineNumber = 1 });
        var second = Invoice(referenciaId, "F-2");
        second.Lines.Add(new InvoiceLineEntity { LineNumber = 1 });
        // Los XML y PDF no traen LN: todos sus renglones lo tienen vacío.
        var xml = Invoice(referenciaId, "F-XML");
        xml.Lines.Add(new InvoiceLineEntity());
        xml.Lines.Add(new InvoiceLineEntity());

        await AddAsync(referenciaId, userId, first, second, xml);

        await using var verify = db.CreateContext();
        (await verify.InvoiceLines.CountAsync(line => line.Invoice.ReferenciaId == referenciaId, _ct)).ShouldBe(4);
    }

    [Fact]
    public async Task GetInvoiceNumbersAsync_NoCuentaLasDeDocumentosRechazadosNiDeOtraReferencia()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var (otherReferenciaId, otherUserId) = await ReferenciaAsync();
        await AddAsync(referenciaId, userId, Invoice(referenciaId, "vigente-1"));
        await AddAsync(otherReferenciaId, otherUserId, Invoice(otherReferenciaId, "DE-OTRA"));
        var rejectedId = await AddAsync(referenciaId, userId, Invoice(referenciaId, "RECHAZADA"));
        await using var context = db.CreateContext();
        (await context.Documents.SingleAsync(d => d.Id == rejectedId, _ct)).Status = nameof(DocumentStatusEnum.ERROR);
        await context.SaveChangesAsync(_ct);

        var numbers = await new InvoiceLayoutRepository(context).GetInvoiceNumbersAsync(referenciaId, _ct);

        numbers.ShouldHaveSingleItem();
        numbers.Contains("VIGENTE-1").ShouldBeTrue();
    }

    [Fact]
    public async Task FindSupplierIdByNameAsync_IgnoraMayusculasYRegresaElPrimero()
    {
        var name = $"Proveedor {Guid.NewGuid():N}";
        await using var context = db.CreateContext();
        var first = new SupplierEntity { Name = name };
        context.Suppliers.Add(first);
        await context.SaveChangesAsync(_ct);
        context.Suppliers.Add(new SupplierEntity { Name = name });
        await context.SaveChangesAsync(_ct);
        var repository = new InvoiceLayoutRepository(context);

        (await repository.FindSupplierIdByNameAsync(name.ToUpperInvariant(), _ct)).ShouldBe(first.Id);
        (await repository.FindSupplierIdByNameAsync($"{name} S.A.", _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task GetLoadAsync_DocumentoQueNoEsLayout_RegresaNull()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var xml = Invoice(referenciaId, "F-XML");
        xml.ReadSource = "XML";
        var documentId = await AddAsync(referenciaId, userId, xml);

        await using var context = db.CreateContext();
        (await new InvoiceLayoutRepository(context).GetLoadAsync(documentId, _ct)).ShouldBeNull();
        (await new InvoiceLayoutRepository(context).GetLoadAsync(int.MaxValue, _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task GetByDocumentIdAsync_VariasFacturas_RegresaLaPedidaOLaPrimera()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var second = Invoice(referenciaId, "F-2");
        var documentId = await AddAsync(referenciaId, userId, Invoice(referenciaId, "F-1"), second);
        var otherDocumentId = await AddAsync(referenciaId, userId, Invoice(referenciaId, "F-3"));

        await using var context = db.CreateContext();
        var repository = new InvoiceRepository(context);

        (await repository.GetByDocumentIdAsync(documentId, _ct)).ShouldNotBeNull().InvoiceNumber.ShouldBe("F-1");
        (await repository.GetByDocumentIdAsync(new InvoiceKey(documentId, second.Id), _ct)).ShouldNotBeNull().InvoiceNumber.ShouldBe("F-2");
        (await repository.GetForEditAsync(new InvoiceKey(documentId, second.Id), _ct)).ShouldNotBeNull().InvoiceNumber.ShouldBe("F-2");
        // La factura existe, pero no en ese documento.
        (await repository.GetByDocumentIdAsync(new InvoiceKey(otherDocumentId, second.Id), _ct)).ShouldBeNull();
        (await repository.GetDocumentInvoicesAsync(documentId, _ct)).Select(i => i.InvoiceNumber).ShouldBe(["F-1", "F-2"]);
    }

    [Fact]
    public async Task GetProgressAsync_LayoutConUnaFacturaSinConfirmar_ElDocumentoNoCuentaComoConfirmado()
    {
        var (referenciaId, userId) = await ReferenciaAsync();
        var confirmed = Invoice(referenciaId, "F-1");
        confirmed.IsConfirmed = true;
        var pending = Invoice(referenciaId, "F-2");
        await AddAsync(referenciaId, userId, confirmed, pending);

        await using var context = db.CreateContext();
        var repository = new InvoiceRepository(context);
        (await repository.GetProgressAsync(referenciaId, _ct)).ShouldBe(new InvoiceProgress(1, 1, 0));

        (await context.Invoices.SingleAsync(i => i.Id == pending.Id, _ct)).IsConfirmed = true;
        await context.SaveChangesAsync(_ct);
        (await repository.GetProgressAsync(referenciaId, _ct)).ShouldBe(new InvoiceProgress(1, 1, 1));
    }

    private static InvoiceLayoutService Service(SidapaDbContext context, LayoutReadResultDto reading)
    {
        var reader = Substitute.For<ITaxScanClient>();
        reader.ReadLayoutAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(reading);
        return Service(context, reader);
    }

    private static InvoiceLayoutService Service(SidapaDbContext context, ITaxScanClient reader)
    {
        var documents = Substitute.For<IDocumentService>();
        documents.StoreFileAsync(Arg.Any<UploadDocumentDto>(), Arg.Any<CancellationToken>())
            .Returns(_ => new StoredFileDto($"referencias/{Guid.NewGuid():N}/layout.xls", "layout.xls", 3, new DateTime(2026, 11, 23, 10, 5, 0)));
        return new InvoiceLayoutService(new InvoiceLayoutRepository(context), new InvoiceRepository(context),
            new ReferenciaRepository(context), documents, Substitute.For<IDocumentFileValidator>(), reader, new UnitOfWork(context),
            TimeProvider.System);
    }

    private static LoadInvoiceLayoutDto Upload(int referenciaId, int userId) =>
        new(referenciaId, "layout.xls", 3, new MemoryStream([1, 2, 3]), userId);

    private static List<LayoutInvoiceDto> Layout()
    {
        var supplier = $"Proveedor {Guid.NewGuid():N}";
        return LineCounts.Select((lines, index) => new LayoutInvoiceDto(index + 2, $"26020{index}", new DateOnly(2026, 2, 10), supplier,
            100m * lines, null, null, null, null, "FCA", "1", "MXP", "FRA",
            Enumerable.Range(1, lines).Select(number => new LayoutLineDto(number, $"P-{number}", "3304999900", "Cream", "Crema", "FRA",
                true, "6", 2m, 50m, null, 100m, [], [], [])).ToList(), [], [])).ToList();
    }

    private static InvoiceEntity Invoice(int referenciaId, string number) =>
        new() { ReferenciaId = referenciaId, InvoiceNumber = number, ReadSource = InvoiceLayoutRule.ReadSource };

    // Por el repositorio que usa la pantalla de la factura, en un contexto nuevo.
    private async Task<List<InvoiceLineEntity>> SavedLinesAsync(InvoiceLayoutLoadDto load, int invoiceIndex)
    {
        await using var context = db.CreateContext();
        var invoice = await new InvoiceRepository(context)
            .GetByDocumentIdAsync(new InvoiceKey(load.Document.DocumentId, load.Invoices[invoiceIndex].InvoiceId), _ct);
        return invoice.ShouldNotBeNull().Lines.OrderBy(line => line.Id).ToList();
    }

    private async Task<int> AddAsync(int referenciaId, int userId, params InvoiceEntity[] invoices)
    {
        var document = new DocumentEntity
        {
            ReferenciaId = referenciaId,
            DocumentTypeId = (short)DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR,
            FileName = "layout.xls",
            BucketPath = $"referencias/{Guid.NewGuid():N}/layout.xls",
            SizeInBytes = 3,
            Status = nameof(DocumentStatusEnum.RECIBIDO),
            UploadedByUserId = userId,
            UploadedAt = new DateTime(2026, 11, 23, 10, 5, 0)
        };
        await using var context = db.CreateContext();
        await new InvoiceLayoutRepository(context).AddAsync(document, invoices, [], _ct);
        return document.Id;
    }

    private async Task<(int ReferenciaId, int UserId)> ReferenciaAsync()
    {
        await using var context = db.CreateContext();
        var client = await TestData.ClientAsync(context);
        var user = await TestData.UserAsync(context);
        return ((await TestData.ReferenciaAsync(context, client.Id, ReferenciaStatusEnum.EXPEDIENTE_COMPLETO)).Id, user.Id);
    }
}
