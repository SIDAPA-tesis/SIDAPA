using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.infraestructure.Persistence;
using SIDAPA.infraestructure.Repositories;
using SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.Repositories.CustomDeclaration.Invoices;

/// <summary>
/// Corregir y confirmar facturas contra PostgreSQL real (HU-07 / SCRUM-78, SCRUM-80): lo que agrega <see cref="InvoiceRepository"/>
/// y que la corrección, su registro y el estatus se guarden juntos o no se guarden.
/// </summary>
[Collection(PostgresCollection.Name)]
public class InvoiceEditingRepositoryTests(PostgresFixture db)
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task UpdateLineAsync_GuardaRenglonAvisosSeguridadYRegistro()
    {
        var (documentId, lineId, userId, _) = await ReadInvoiceAsync(ReferenciaStatusEnum.FACTURA_LEIDA);

        await using (var context = db.CreateContext())
            await Service(context).UpdateLineAsync(Edit(documentId, lineId), userId, _ct);

        await using var verify = db.CreateContext();
        var saved = (await new InvoiceRepository(verify).GetByDocumentIdAsync(documentId, _ct)).ShouldNotBeNull();
        var line = saved.Lines.Single();
        (line.UnitPrice, line.Amount, line.WeightKg).ShouldBe((126m, 1260m, 12.345m));
        line.FieldConfidence.ShouldBeEmpty();
        saved.ReadWarnings.ShouldHaveSingleItem().ShouldContain("diferencia de 5.00");
        (await verify.InvoiceChanges.Where(c => c.InvoiceId == saved.Id).Select(c => c.Field).ToListAsync(_ct))
            .ShouldBe(["precio_unitario", "importe", "peso"], ignoreOrder: true);
    }

    [Fact]
    public async Task UpdateLineAsync_FallaElRegistro_TambienDeshaceLaCorreccion()
    {
        var (documentId, lineId, _, _) = await ReadInvoiceAsync(ReferenciaStatusEnum.FACTURA_LEIDA);
        const int unknownUserId = int.MaxValue;   // viola la llave foránea del registro

        await using (var context = db.CreateContext())
            await Should.ThrowAsync<DbUpdateException>(() =>
                Service(context).UpdateLineAsync(Edit(documentId, lineId), unknownUserId, _ct));

        await using var verify = db.CreateContext();
        (await verify.Set<InvoiceLineEntity>().SingleAsync(l => l.Id == lineId, _ct)).UnitPrice.ShouldBe(125.50m);
    }

    [Fact]
    public async Task UpdateHeaderAsync_GuardaDatosAvisosSeguridadYRegistro()
    {
        var (documentId, _, userId, _) = await ReadInvoiceAsync(ReferenciaStatusEnum.FACTURA_LEIDA);
        await using (var context = db.CreateContext())
        {
            var read = (await new InvoiceRepository(context).GetForEditAsync(documentId, _ct)).ShouldNotBeNull();
            read.CurrencyCode = null;
            read.ReadWarnings = ["No se encontró la moneda."];
            read.FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.Total] = 60m };
            await context.SaveChangesAsync(_ct);
        }

        await using (var context = db.CreateContext())
            await Service(context).UpdateHeaderAsync(
                new UpdateInvoiceHeaderDto(documentId, "F-CORREGIDA", new DateOnly(2026, 11, 29), "MXP", "CIF", 1250.55m), userId, _ct);

        await using var verify = db.CreateContext();
        var saved = (await new InvoiceRepository(verify).GetByDocumentIdAsync(documentId, _ct)).ShouldNotBeNull();
        (saved.InvoiceNumber, saved.InvoiceDate, saved.CurrencyCode, saved.IncotermCode, saved.ValueInCurrency)
            .ShouldBe(("F-CORREGIDA", new DateOnly(2026, 11, 29), "MXP", "CIF", 1250.55m));
        saved.FieldConfidence.ShouldBeEmpty();
        saved.ReadWarnings.ShouldHaveSingleItem().ShouldContain("diferencia de 4.45");
        (await verify.InvoiceChanges.Where(c => c.InvoiceId == saved.Id && c.InvoiceLineId == null).Select(c => c.Field).ToListAsync(_ct))
            .ShouldBe(["numero_factura", "fecha_factura", "clave_moneda", "incoterm", "valor_moneda"], ignoreOrder: true);
    }

    [Fact]
    public async Task ConfirmAsync_FaltaUnDatoGeneral_NiLaConfirmaNiMueveLaReferencia()
    {
        var (documentId, _, userId, referenciaId) = await ReadInvoiceAsync(ReferenciaStatusEnum.FACTURA_LEIDA);
        await using (var context = db.CreateContext())
            await context.Invoices.Where(i => i.DocumentId == documentId).ExecuteUpdateAsync(s => s.SetProperty(i => i.IncotermCode, (string?)null), _ct);

        await using (var context = db.CreateContext())
            await Should.ThrowAsync<InvoiceIncompleteException>(() => Service(context).ConfirmAsync(documentId, userId, _ct));

        await using var verify = db.CreateContext();
        (await verify.Invoices.SingleAsync(i => i.DocumentId == documentId, _ct)).IsConfirmed.ShouldBeFalse();
        (await verify.Referencias.SingleAsync(r => r.Id == referenciaId, _ct)).StatusId.ShouldBe((short)ReferenciaStatusEnum.FACTURA_LEIDA);
    }

    [Fact]
    public async Task ConfirmAsync_UnicaFactura_ConfirmaYDejaElCambioEnLaBitacora()
    {
        var (documentId, _, userId, referenciaId) = await ReadInvoiceAsync(ReferenciaStatusEnum.FACTURA_LEIDA);

        await using (var context = db.CreateContext())
            (await Service(context).ConfirmAsync(documentId, userId, _ct)).ShouldBe(ReferenciaStatusEnum.FACTURA_CONFIRMADA);

        await using var verify = db.CreateContext();
        (await verify.Invoices.SingleAsync(i => i.DocumentId == documentId, _ct)).IsConfirmed.ShouldBeTrue();
        (await verify.Referencias.SingleAsync(r => r.Id == referenciaId, _ct)).StatusId.ShouldBe((short)ReferenciaStatusEnum.FACTURA_CONFIRMADA);
        (await verify.StatusHistories.SingleAsync(h => h.ReferenciaId == referenciaId, _ct)).UserId.ShouldBe(userId);
    }

    [Fact]
    public async Task GetProgressAsync_NoCuentaLasRechazadasNiOtrosDocumentos()
    {
        var (_, _, userId, referenciaId) = await ReadInvoiceAsync(ReferenciaStatusEnum.EXPEDIENTE_COMPLETO);
        await using var context = db.CreateContext();
        await TestData.DocumentAsync(context, referenciaId, userId);   // todavía sin leer
        await TestData.DocumentAsync(context, referenciaId, userId, DocumentTypeEnum.LISTA_EMPAQUE);
        await RejectedInvoiceDocumentAsync(context, referenciaId, userId);

        (await new InvoiceRepository(context).GetProgressAsync(referenciaId, _ct)).ShouldBe(new InvoiceProgress(2, 1, 0));
    }

    [Fact]
    public async Task GetFullyReadReferenciasAsync_SoloExpedienteCompletoConTodoLeido()
    {
        var ready = await ReadInvoiceAsync(ReferenciaStatusEnum.EXPEDIENTE_COMPLETO);
        var inReview = await ReadInvoiceAsync(ReferenciaStatusEnum.EN_REVISION);
        var withUnread = await ReadInvoiceAsync(ReferenciaStatusEnum.EXPEDIENTE_COMPLETO);
        await using var context = db.CreateContext();
        await RejectedInvoiceDocumentAsync(context, ready.ReferenciaId, ready.UserId);   // no estorba: ya se reemplazó
        await TestData.DocumentAsync(context, withUnread.ReferenciaId, withUnread.UserId);

        var found = await new InvoiceRepository(context).GetFullyReadReferenciasAsync(_ct);

        found.ShouldContain(new ReadReferenciaDto(ready.ReferenciaId, ready.UserId));
        found.Select(r => r.ReferenciaId).ShouldNotContain(inReview.ReferenciaId);
        found.Select(r => r.ReferenciaId).ShouldNotContain(withUnread.ReferenciaId);
    }

    [Fact]
    public async Task GetLineOptionsAsync_RegresaClaveYNombreOrdenados()
    {
        await using var context = db.CreateContext();

        var options = await new InvoiceRepository(context).GetLineOptionsAsync(_ct);

        options.Units.ShouldContain(new CatalogOptionDto("6", "Pieza"));
        options.Units.Count.ShouldBe(22);
        options.Countries.Select(c => c.Code).ShouldContain("MEX");
    }

    [Fact]
    public async Task GetHeaderOptionsAsync_RegresaClaveYNombreOrdenadosPorClave()
    {
        await using var context = db.CreateContext();

        var options = await new InvoiceRepository(context).GetHeaderOptionsAsync(_ct);

        options.Currencies.ShouldContain(new CatalogOptionDto("MXP", "Peso"));
        options.Incoterms.Count.ShouldBe(11);
        options.Incoterms.Select(i => i.Code).ShouldBeInOrder();
    }

    private static IInvoiceEditingService Service(SidapaDbContext context)
    {
        var invoices = new InvoiceRepository(context);
        var referencias = new ReferenciaRepository(context);
        var unitOfWork = new UnitOfWork(context);
        return new InvoiceEditingService(invoices, referencias,
            new InvoiceChangeService(new InvoiceChangeRepository(context), TimeProvider.System),
            new InvoiceStatusService(invoices, referencias, unitOfWork, TimeProvider.System), unitOfWork);
    }

    // TestData.InvoiceAsync: 10 piezas a 125.50, total 1,255.00.
    private static UpdateInvoiceLineDto Edit(int documentId, int lineId) =>
        new(documentId, lineId, 10m, "6", 126m, "Crema hidratante", "FRA", 12.345m);

    private async Task<(int DocumentId, int LineId, int UserId, int ReferenciaId)> ReadInvoiceAsync(ReferenciaStatusEnum status)
    {
        await using var context = db.CreateContext();
        var client = await TestData.ClientAsync(context);
        var user = await TestData.UserAsync(context);
        ReferenciaEntity referencia = await TestData.ReferenciaAsync(context, client.Id, status);
        referencia.CapturadorId = user.Id;
        var document = await TestData.DocumentAsync(context, referencia.Id, user.Id);
        var invoice = await TestData.InvoiceAsync(context, referencia.Id);
        invoice.DocumentId = document.Id;
        invoice.Lines.Single().FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m };
        await context.SaveChangesAsync(_ct);
        return (document.Id, invoice.Lines.Single().Id, user.Id, referencia.Id);
    }

    private async Task RejectedInvoiceDocumentAsync(SidapaDbContext context, int referenciaId, int userId)
    {
        var rejected = await TestData.DocumentAsync(context, referenciaId, userId);
        rejected.Status = nameof(DocumentStatusEnum.ERROR);
        await context.SaveChangesAsync(_ct);
    }
}
