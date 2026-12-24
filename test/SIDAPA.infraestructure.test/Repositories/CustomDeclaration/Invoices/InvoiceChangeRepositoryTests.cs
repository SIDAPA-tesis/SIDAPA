using Microsoft.EntityFrameworkCore;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.Repositories.CustomDeclaration.Invoices;

/// <summary>
/// <see cref="InvoiceChangeRepository"/> contra PostgreSQL real (SCRUM-79 · HU-07): guardar el registro de cambios de
/// una factura, leer su historial con el nombre de quién cambió cada dato y conservarlo si se borra el renglón.
/// </summary>
[Collection(PostgresCollection.Name)]
public class InvoiceChangeRepositoryTests(PostgresFixture db)
{
    private static readonly DateTime Base = new(2026, 12, 5, 18, 0, 0);
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private static InvoiceChangeEntity Change(int invoiceId, int? lineId, int userId, string field, DateTime at) => new()
    {
        InvoiceId = invoiceId,
        InvoiceLineId = lineId,
        Field = field,
        OldValue = "125.5",
        NewValue = "126",
        ChangedByUserId = userId,
        ChangedAt = at
    };

    private async Task<(int InvoiceId, int LineId, int UserId)> InvoiceAsync()
    {
        await using var arrange = db.CreateContext();
        var user = await TestData.UserAsync(arrange);
        var client = await TestData.ClientAsync(arrange);
        var referencia = await TestData.ReferenciaAsync(arrange, client.Id);
        var invoice = await TestData.InvoiceAsync(arrange, referencia.Id);
        return (invoice.Id, invoice.Lines.Single().Id, user.Id);
    }

    [Fact]
    public async Task AddRangeAsync_GuardaTodosLosCambiosConSuValorAntesYDespues()
    {
        var (invoiceId, lineId, userId) = await InvoiceAsync();
        var changes = new[]
        {
            Change(invoiceId, lineId, userId, "precio_unitario", Base),
            Change(invoiceId, lineId, userId, "importe", Base)
        };

        await using (var context = db.CreateContext())
            await new InvoiceChangeRepository(context).AddRangeAsync(changes, _ct);

        changes.ShouldAllBe(x => x.Id > 0);
        await using var assert = db.CreateContext();
        var saved = await assert.InvoiceChanges.Where(x => x.InvoiceId == invoiceId).OrderBy(x => x.Id).ToListAsync(_ct);
        saved.Select(x => x.Field).ShouldBe(["precio_unitario", "importe"], ignoreOrder: false);
        saved.ShouldAllBe(x => x.OldValue == "125.5" && x.NewValue == "126" && x.ChangedAt == Base);
    }

    [Fact]
    public async Task GetByInvoiceAsync_SoloDeLaFactura_MasRecientePrimero_ConNombreDelUsuario()
    {
        var (invoiceId, lineId, userId) = await InvoiceAsync();
        var (otherInvoiceId, _, _) = await InvoiceAsync();
        await using (var arrange = db.CreateContext())
        {
            arrange.InvoiceChanges.AddRange(
                Change(invoiceId, lineId, userId, "precio_unitario", Base),
                Change(invoiceId, null, userId, "valor_moneda", Base.AddMinutes(5)),
                Change(otherInvoiceId, null, userId, "incoterm", Base.AddMinutes(10)));
            await arrange.SaveChangesAsync(_ct);
        }

        await using var context = db.CreateContext();
        var history = await new InvoiceChangeRepository(context).GetByInvoiceAsync(invoiceId, _ct);

        history.Select(x => x.Field).ShouldBe(["valor_moneda", "precio_unitario"], ignoreOrder: false);
        history.ShouldAllBe(x => x.ChangedByUserName == "Usuario de prueba");
    }

    [Fact]
    public async Task BorrarElRenglon_ConservaSuHistorialLigadoSoloALaFactura()
    {
        var (invoiceId, lineId, userId) = await InvoiceAsync();
        await using (var arrange = db.CreateContext())
        {
            arrange.InvoiceChanges.Add(Change(invoiceId, lineId, userId, "precio_unitario", Base));
            await arrange.SaveChangesAsync(_ct);
        }

        await using (var context = db.CreateContext())
            await context.InvoiceLines.Where(x => x.Id == lineId).ExecuteDeleteAsync(_ct);

        await using var assert = db.CreateContext();
        var kept = await assert.InvoiceChanges.SingleAsync(x => x.InvoiceId == invoiceId, _ct);
        kept.InvoiceLineId.ShouldBeNull();
    }
}
