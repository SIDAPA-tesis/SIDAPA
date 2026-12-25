using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.External.CloudStorage;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.External.CloudStorage;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.infraestructure.Persistence;
using SIDAPA.infraestructure.Repositories;
using SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.Repositories.CustomDeclaration.Invoices;

/// <summary>
/// Procedimiento de aceptación de HU-07 (SCRUM-81) contra PostgreSQL real, desde la lectura hasta la confirmación. Cada paso
/// usa su propio contexto, como en peticiones distintas: lo que se ve es lo que quedó guardado. La pantalla la recorre
/// FacturasAceptacionTests.
/// </summary>
[Collection(PostgresCollection.Name)]
public class InvoiceAcceptanceTests(PostgresFixture db)
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task AbrirFacturaLeida_SoloTraeComoDudososLosDatosBajoElUmbral()
    {
        var (documentId, _, _) = await ReadInvoiceAsync(Reading());

        var invoice = await OpenAsync(documentId);

        invoice.LowConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70m });
        invoice.Lines[0].LowConfidence.ShouldBe(new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 84.9m });
        invoice.Lines[1].LowConfidence.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task CorregirUnPrecio_QuedanGuardadosLosTotalesYQuienLoCambioConElAntesYElDespues()
    {
        var (documentId, userId, _) = await ReadInvoiceAsync(Reading());
        var before = await OpenAsync(documentId);
        (before.LinesTotal, before.Difference).ShouldBe((1455m, 5m));

        await using (var context = db.CreateContext())
            await Editing(context).UpdateLineAsync(Edit(documentId, before.Lines[0]) with { UnitPrice = 126m }, userId, _ct);

        var after = await OpenAsync(documentId);
        (after.Lines[0].UnitPrice, after.Lines[0].Amount).ShouldBe((126m, 1260m));
        (after.LinesTotal, after.Total, after.Difference).ShouldBe((1460m, 1460m, 0m));
        after.Warnings.ShouldBeEmpty();
        after.Lines[0].LowConfidence.ShouldNotBeNull().ShouldBeEmpty();

        await using var verify = db.CreateContext();
        var invoiceId = await verify.Invoices.Where(i => i.DocumentId == documentId).Select(i => i.Id).SingleAsync(_ct);
        var history = await new InvoiceChangeRepository(verify).GetByInvoiceAsync(invoiceId, _ct);
        history.Select(c => (c.Field, c.OldValue, c.NewValue)).ShouldBe(
            [("precio_unitario", "125.5", "126"), ("importe", "1255", "1260")], ignoreOrder: true);
        history.ShouldAllBe(c => c.ChangedByUserId == userId && c.ChangedByUserName == "Usuario de prueba" && c.InvoiceLineId == before.Lines[0].Id);
    }

    [Fact]
    public async Task ConfirmarConUnObligatorioVacio_NoSeConfirmaHastaCompletarlo()
    {
        var reading = Reading();
        var (documentId, userId, referenciaId) = await ReadInvoiceAsync(
            reading with { Lines = [reading.Lines[0], reading.Lines[1] with { Unit = null }] });

        await using (var context = db.CreateContext())
            await Should.ThrowAsync<InvoiceIncompleteException>(() => Editing(context).ConfirmAsync(documentId, userId, _ct));

        var rejected = await OpenAsync(documentId);
        rejected.IsConfirmed.ShouldBeFalse();
        rejected.MissingFields.ShouldBe([new MissingInvoiceField(2, "clave_unidad")]);
        (await StatusAsync(referenciaId)).ShouldBe(ReferenciaStatusEnum.FACTURA_LEIDA);

        await using (var context = db.CreateContext())
            await Editing(context).UpdateLineAsync(Edit(documentId, rejected.Lines[1]) with { UnitCode = "6" }, userId, _ct);
        await using (var context = db.CreateContext())
            await Editing(context).ConfirmAsync(documentId, userId, _ct);

        (await OpenAsync(documentId)).IsConfirmed.ShouldBeTrue();
        (await StatusAsync(referenciaId)).ShouldBe(ReferenciaStatusEnum.FACTURA_CONFIRMADA);
    }

    // Renglones: 1,255.00 + 200.00 = 1,455.00 contra un total de 1,460.00. El precio correcto del primero es 126.
    private static InvoiceReadResultDto Reading() => new("XML", "F-1", new DateOnly(2026, 2, 12), "USD", "FOB", null, 1460m,
        [
            new InvoiceLineDto("SIS-101", "Crema", 10m, "6", 125.50m, 1255m, "FRA", 84.9m,
                new Dictionary<string, decimal> { [InvoiceReadField.Quantity] = 85m, [InvoiceReadField.UnitPrice] = 84.9m }),
            new InvoiceLineDto("SIS-102", "Perfume", 1m, "6", 200m, 200m, "FRA", 99m)
        ],
        [], new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70m, [InvoiceReadField.Total] = 85m });

    private static UpdateInvoiceLineDto Edit(int documentId, InvoiceDetailLineDto line) => new(documentId, line.Id,
        line.Quantity ?? 0m, line.UnitCode ?? "", line.UnitPrice ?? 0m, line.Description, line.OriginCountryCode, line.WeightKg);

    private async Task<(int DocumentId, int UserId, int ReferenciaId)> ReadInvoiceAsync(InvoiceReadResultDto reading)
    {
        await using var context = db.CreateContext();
        var client = await TestData.ClientAsync(context);
        var user = await TestData.UserAsync(context);
        var referencia = await TestData.ReferenciaAsync(context, client.Id, ReferenciaStatusEnum.FACTURA_LEIDA);
        var document = await TestData.DocumentAsync(context, referencia.Id, user.Id);

        var reader = Substitute.For<ITaxScanClient>();
        reader.ReadInvoiceAsync(Arg.Any<Stream>(), document.FileName, Arg.Any<CancellationToken>()).Returns(reading);
        var bucket = Substitute.For<ICloudStorageService>();
        bucket.DownloadAsync(document.BucketPath, Arg.Any<CancellationToken>())
            .Returns(_ => new CloudStorageDownloadResult(new MemoryStream(), "text/xml", 0));
        await new InvoiceReadingService(new InvoiceRepository(context), reader, bucket).ReadAsync(
            new UnreadInvoiceDocumentDto(document.Id, referencia.Id, document.FileName, document.BucketPath), _ct);

        return (document.Id, user.Id, referencia.Id);
    }

    private async Task<InvoiceDetailDto> OpenAsync(int documentId)
    {
        await using var context = db.CreateContext();
        var query = new InvoiceQueryService(new InvoiceRepository(context), Substitute.For<IExpectedInvoiceProvider>());
        return (await query.GetByDocumentAsync(documentId, _ct)).ShouldNotBeNull().Invoice.ShouldNotBeNull();
    }

    private async Task<ReferenciaStatusEnum> StatusAsync(int referenciaId)
    {
        await using var context = db.CreateContext();
        return (ReferenciaStatusEnum)await context.Referencias.Where(r => r.Id == referenciaId).Select(r => r.StatusId).SingleAsync(_ct);
    }

    private static InvoiceEditingService Editing(SidapaDbContext context)
    {
        var invoices = new InvoiceRepository(context);
        var referencias = new ReferenciaRepository(context);
        var unitOfWork = new UnitOfWork(context);
        return new InvoiceEditingService(invoices, referencias,
            new InvoiceChangeService(new InvoiceChangeRepository(context), TimeProvider.System),
            new InvoiceStatusService(invoices, referencias, unitOfWork, TimeProvider.System), unitOfWork);
    }
}
