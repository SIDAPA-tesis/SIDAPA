using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.infraestructure.Persistence;
using SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.Repositories.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceRepository"/> contra PostgreSQL real (HU-06 / SCRUM-73).</summary>
[Collection(PostgresCollection.Name)]
public class InvoiceRepositoryTests(PostgresFixture db)
{
    private const string DifferenceWarning =
        "Los renglones suman 3,184,137.51 y el total de la factura es 3,184,147.51: diferencia de 10.00.";

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetUnreadInvoiceDocumentsAsync_SoloFacturasQueTodaviaNoSeLeyeron()
    {
        await using var arrange = db.CreateContext();
        var (referencia, uploaderId) = await ReferenciaAsync(arrange);
        var unread = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId);
        var alreadyRead = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId);
        var packingList = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId,
            DocumentTypeEnum.LISTA_EMPAQUE);
        arrange.Invoices.Add(new InvoiceEntity { ReferenciaId = referencia.Id, DocumentId = alreadyRead.Id, ReadSource = "XML" });
        await arrange.SaveChangesAsync(_ct);

        await using var context = db.CreateContext();
        var pending = await new InvoiceRepository(context).GetUnreadInvoiceDocumentsAsync(_ct);

        var ids = pending.Select(document => document.DocumentId).ToList();
        ids.ShouldContain(unread.Id);
        ids.ShouldNotContain(alreadyRead.Id);
        ids.ShouldNotContain(packingList.Id);
        pending.Single(document => document.DocumentId == unread.Id)
            .ShouldBe(new UnreadInvoiceDocumentDto(unread.Id, referencia.Id, unread.FileName, unread.BucketPath));
    }

    [Fact]
    public async Task AddAsync_LecturaIncompleta_GuardaFacturaRenglonesProveedorYAvisos()
    {
        await using var arrange = db.CreateContext();
        var (referencia, uploaderId) = await ReferenciaAsync(arrange);
        var document = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId);
        var invoice = new InvoiceEntity
        {
            ReferenciaId = referencia.Id,
            DocumentId = document.Id,
            Supplier = new SupplierEntity { Name = "SISLEY MEXICO SA DE CV", TaxId = $"SIS-{document.Id}" },
            InvoiceNumber = "A2602004788",
            ValueInCurrency = 3_184_147.51m,
            ReadSource = "XML",
            ReadWarnings = [DifferenceWarning],
            Lines =
            [
                new InvoiceLineEntity { PartNumber = "P-1", Quantity = 1000m, UnitPrice = 3000m, Amount = 3_000_000.00m },
                new InvoiceLineEntity { PartNumber = "P-2", Quantity = 1m, UnitPrice = 184_137.51m, Amount = 184_137.51m }
            ]
        };

        await using (var context = db.CreateContext())
            await new InvoiceRepository(context).AddAsync(invoice, _ct);

        await using var verify = db.CreateContext();
        var saved = await verify.Invoices.Include(x => x.Lines).Include(x => x.Supplier)
            .SingleAsync(x => x.DocumentId == document.Id, _ct);
        (saved.InvoiceNumber, saved.CurrencyCode, saved.IncotermCode, saved.InvoiceDate).ShouldBe(("A2602004788", null, null, null));
        saved.ReadWarnings.ShouldBe([DifferenceWarning]);
        saved.Supplier.ShouldNotBeNull().CountryCode.ShouldBeNull();
        saved.Lines.Select(line => line.Amount).OrderBy(amount => amount).ShouldBe([184_137.51m, 3_000_000.00m]);
        saved.Lines.ShouldAllBe(line => line.UnitCode == null && line.OriginCountryCode == null);
    }

    [Fact]
    public async Task AddAsync_SinAvisos_GuardaLaListaVacia()
    {
        await using var arrange = db.CreateContext();
        var (referencia, _) = await ReferenciaAsync(arrange);

        await using (var context = db.CreateContext())
            await new InvoiceRepository(context).AddAsync(new InvoiceEntity { ReferenciaId = referencia.Id, ReadSource = "XML" }, _ct);

        await using var verify = db.CreateContext();
        var saved = await verify.Invoices.SingleAsync(x => x.ReferenciaId == referencia.Id, _ct);
        saved.ReadWarnings.ShouldBeEmpty();
        saved.FieldConfidence.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddAsync_SeguridadPorDato_SeGuardaEnJsonbYSeLeeIgual()
    {
        await using var arrange = db.CreateContext();
        var (referencia, uploaderId) = await ReferenciaAsync(arrange);
        var document = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId);
        var invoice = new InvoiceEntity
        {
            ReferenciaId = referencia.Id,
            DocumentId = document.Id,
            ReadSource = "OCR",
            FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70.25m, [InvoiceReadField.SupplierName] = 100m },
            Lines = [new InvoiceLineEntity { PartNumber = "P-1", FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m } }]
        };

        await using (var context = db.CreateContext())
            await new InvoiceRepository(context).AddAsync(invoice, _ct);

        await using var verify = db.CreateContext();
        var saved = (await new InvoiceRepository(verify).GetByDocumentIdAsync(document.Id, _ct)).ShouldNotBeNull();
        saved.FieldConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70.25m, [InvoiceReadField.SupplierName] = 100m });
        saved.Lines.Single().FieldConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m });
    }

    [Fact]
    public async Task FieldConfidence_CambiarUnValorDelDiccionario_SeDetectaYSeGuarda()
    {
        await using var arrange = db.CreateContext();
        var (referencia, _) = await ReferenciaAsync(arrange);
        var invoice = new InvoiceEntity
        {
            ReferenciaId = referencia.Id,
            ReadSource = "OCR",
            FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.Total] = 50m }
        };
        arrange.Invoices.Add(invoice);
        await arrange.SaveChangesAsync(_ct);

        invoice.FieldConfidence[InvoiceReadField.Total] = 90m;   // se cambia el diccionario, no se reemplaza
        await arrange.SaveChangesAsync(_ct);

        await using var verify = db.CreateContext();
        (await verify.Invoices.SingleAsync(x => x.Id == invoice.Id, _ct)).FieldConfidence[InvoiceReadField.Total].ShouldBe(90m);
    }

    [Fact]
    public async Task FindSupplierIdByTaxIdAsync_RegresaElProveedorConEseIdFiscal()
    {
        await using var arrange = db.CreateContext();
        var taxId = $"TAX-{Guid.NewGuid():N}"[..30];
        var supplier = new SupplierEntity { Name = "Proveedor", TaxId = taxId };
        arrange.Suppliers.Add(supplier);
        await arrange.SaveChangesAsync(_ct);

        await using var context = db.CreateContext();
        var repository = new InvoiceRepository(context);

        (await repository.FindSupplierIdByTaxIdAsync(taxId, _ct)).ShouldBe(supplier.Id);
        (await repository.FindSupplierIdByTaxIdAsync("ID-FISCAL-QUE-NO-EXISTE", _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task FilterActiveCodesAsync_SoloRegresaLosCodigosVigentesDelCatalogo()
    {
        await using var arrange = db.CreateContext();
        await CurrencyAsync(arrange, "XTS", isActive: true);
        await CurrencyAsync(arrange, "XXX", isActive: false);

        await using var context = db.CreateContext();
        var active = await new InvoiceRepository(context).FilterActiveCodesAsync(
            new CatalogCodesDto(new HashSet<string> { "XTS", "XXX", "ZZZ" }, new HashSet<string>(), new HashSet<string>(),
                new HashSet<string>()), _ct);

        active.Currencies.ShouldBe(new HashSet<string> { "XTS" });
    }

    [Fact]
    public async Task FilterActiveCodesAsync_ClavesDelJuegoDePrueba_VienenSembradasPorLasMigraciones()
    {
        await using var context = db.CreateContext();
        var requested = new CatalogCodesDto(new HashSet<string> { "USD", "EUR" }, new HashSet<string> { "FOB", "DAP" },
            new HashSet<string> { "3", "6", "12" }, new HashSet<string> { "MEX" });

        var active = await new InvoiceRepository(context).FilterActiveCodesAsync(requested, _ct);

        active.Currencies.ShouldBe(requested.Currencies, ignoreOrder: true);
        active.Incoterms.ShouldBe(requested.Incoterms, ignoreOrder: true);
        active.Units.ShouldBe(requested.Units, ignoreOrder: true);
        active.Countries.ShouldBe(requested.Countries, ignoreOrder: true);
    }

    [Fact]
    public async Task GetInvoiceDocumentAsync_SoloRegresaDocumentosDeTipoFactura()
    {
        await using var arrange = db.CreateContext();
        var (referencia, uploaderId) = await ReferenciaAsync(arrange);
        var factura = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId);
        var packingList = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId, DocumentTypeEnum.LISTA_EMPAQUE);

        await using var context = db.CreateContext();
        var repository = new InvoiceRepository(context);

        (await repository.GetInvoiceDocumentAsync(factura.Id, _ct))
            .ShouldBe(new InvoiceDocumentDto(factura.Id, factura.FileName, referencia.Id, referencia.ReferenciaNumber));
        (await repository.GetInvoiceDocumentAsync(packingList.Id, _ct)).ShouldBeNull();
        (await repository.GetInvoiceDocumentAsync(int.MaxValue, _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task GetLatestByFileNamesAsync_MismoArchivoDosVeces_RegresaLaUltimaLecturaConRenglonesYProveedor()
    {
        await using var arrange = db.CreateContext();
        var (referencia, uploaderId) = await ReferenciaAsync(arrange);
        var fileName = $"prueba-{Guid.NewGuid():N}.xml";
        var latestId = 0;
        foreach (var number in new[] { "PRIMERA", "SEGUNDA" })
        {
            var document = await TestData.DocumentAsync(arrange, referencia.Id, uploaderId);
            document.FileName = fileName;
            var saved = await TestData.InvoiceAsync(arrange, referencia.Id);
            saved.DocumentId = document.Id;
            saved.InvoiceNumber = number;
            await arrange.SaveChangesAsync(_ct);
            latestId = saved.Id;
        }

        await using var context = db.CreateContext();
        var found = await new InvoiceRepository(context).GetLatestByFileNamesAsync([fileName, "no-existe.xml"], _ct);

        found.Keys.ShouldBe([fileName]);
        var invoice = found[fileName];
        (invoice.Id, invoice.InvoiceNumber).ShouldBe((latestId, "SEGUNDA"));
        invoice.Lines.ShouldHaveSingleItem().PartNumber.ShouldBe("SIS-001");
        invoice.Supplier.ShouldNotBeNull();
    }

    private static async Task<(ReferenciaEntity Referencia, int UploaderId)> ReferenciaAsync(SidapaDbContext context)
    {
        var client = await TestData.ClientAsync(context);
        var uploader = await TestData.UserAsync(context);
        return (await TestData.ReferenciaAsync(context, client.Id), uploader.Id);
    }

    private static async Task CurrencyAsync(SidapaDbContext context, string code, bool isActive)
    {
        if (await context.Currencies.AnyAsync(c => c.Code == code))
            return;
        context.Currencies.Add(new CurrencyEntity { Code = code, Name = $"Moneda de prueba {code}", IsActive = isActive });
        await context.SaveChangesAsync();
    }
}
