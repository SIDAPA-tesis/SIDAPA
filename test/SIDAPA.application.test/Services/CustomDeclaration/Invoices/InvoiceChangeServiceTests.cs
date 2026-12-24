using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.application.test.Fakes;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.test.Services.CustomDeclaration.Invoices;

/// <summary>
/// Pruebas de <see cref="InvoiceChangeService"/> (SCRUM-79 · HU-07-T04): registro de quién corrigió qué dato de una
/// factura leída, cuándo, y su valor antes y después. Sin BD: los cambios viven en <see cref="FakeInvoiceChangeRepository"/>.
/// </summary>
public class InvoiceChangeServiceTests
{
    private const int InvoiceId = 1;
    private const int LineId = 3;
    private const int CapturadorId = 2;

    private readonly FakeInvoiceChangeRepository _changes = new();
    private readonly FixedTimeProvider _clock = new();
    private readonly InvoiceChangeService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public InvoiceChangeServiceTests()
    {
        _changes.UserNames[CapturadorId] = "Ana Capturadora";
        _service = new InvoiceChangeService(_changes, _clock);
    }

    private static InvoiceLineEntity Line(decimal unitPrice = 125.50m, decimal amount = 1255.00m) => new()
    {
        Id = LineId,
        InvoiceId = InvoiceId,
        PartNumber = "SIS-001",
        Description = "Crema hidratante",
        Quantity = 10m,
        UnitCode = "6",
        UnitPrice = unitPrice,
        Amount = amount,
        OriginCountryCode = "FRA"
    };

    private static InvoiceEntity Invoice(decimal total = 166320.40m) => new()
    {
        Id = InvoiceId,
        InvoiceNumber = "2602004783",
        InvoiceDate = new DateOnly(2026, 11, 28),
        CurrencyCode = "USD",
        IncotermCode = "FOB",
        ValueInCurrency = total
    };

    private DateTime Now => DateTime.SpecifyKind(_clock.GetUtcNow().UtcDateTime, DateTimeKind.Unspecified);

    [Fact]
    public async Task RecordLineEditAsync_CorrigePrecio_GuardaQuienCuandoYValorAntesYDespues()
    {
        var count = await _service.RecordLineEditAsync(Line(), Line(unitPrice: 126m, amount: 1260m), CapturadorId, _ct);

        count.ShouldBe(2);
        _changes.Saved.Select(x => (x.Field, x.OldValue, x.NewValue))
            .ShouldBe([("precio_unitario", "125.5", "126"), ("importe", "1255", "1260")], ignoreOrder: false);
        _changes.Saved.ShouldAllBe(x =>
            x.InvoiceId == InvoiceId && x.InvoiceLineId == LineId && x.ChangedByUserId == CapturadorId);
    }

    [Fact]
    public async Task RecordLineEditAsync_VariosDatos_LlevanLaMismaFechaSinZona()
    {
        await _service.RecordLineEditAsync(Line(), Line(unitPrice: 126m, amount: 1260m), CapturadorId, _ct);

        _changes.Saved.Select(x => x.ChangedAt).Distinct().ShouldHaveSingleItem().ShouldBe(Now);
        _changes.Saved[0].ChangedAt.Kind.ShouldBe(DateTimeKind.Unspecified);   // columna timestamp without time zone
        _changes.SaveCalls.ShouldBe(1);
    }

    [Fact]
    public async Task RecordLineEditAsync_SinCambios_NoGuardaNada()
    {
        var count = await _service.RecordLineEditAsync(Line(), Line(), CapturadorId, _ct);

        count.ShouldBe(0);
        _changes.SaveCalls.ShouldBe(0);
    }

    [Fact]
    public async Task RecordLineEditAsync_RenglonesDistintos_LoRechazaSinGuardar()
    {
        var other = Line();
        other.Id = LineId + 1;

        await Should.ThrowAsync<ArgumentException>(() =>
            _service.RecordLineEditAsync(Line(), other, CapturadorId, _ct));

        _changes.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task RecordHeaderEditAsync_CorrigeTotal_GuardaElCambioSinRenglon()
    {
        var count = await _service.RecordHeaderEditAsync(Invoice(), Invoice(total: 166330.40m), CapturadorId, _ct);

        count.ShouldBe(1);
        var saved = _changes.Saved.ShouldHaveSingleItem();
        saved.InvoiceLineId.ShouldBeNull();
        (saved.Field, saved.OldValue, saved.NewValue).ShouldBe(("valor_moneda", "166320.4", "166330.4"));
    }

    [Fact]
    public async Task RecordHeaderEditAsync_FacturasDistintas_LoRechazaSinGuardar()
    {
        var other = Invoice();
        other.Id = InvoiceId + 1;

        await Should.ThrowAsync<ArgumentException>(() =>
            _service.RecordHeaderEditAsync(Invoice(), other, CapturadorId, _ct));

        _changes.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetHistoryAsync_RegresaElCambioMasRecientePrimeroConElNombreDeQuienLoHizo()
    {
        await _service.RecordLineEditAsync(Line(), Line(unitPrice: 126m, amount: 1255.00m), CapturadorId, _ct);
        _clock.Advance(TimeSpan.FromMinutes(5));
        await _service.RecordHeaderEditAsync(Invoice(), Invoice(total: 166330.40m), CapturadorId, _ct);

        var history = await _service.GetHistoryAsync(InvoiceId, _ct);

        history.Select(x => x.Field).ShouldBe(["valor_moneda", "precio_unitario"], ignoreOrder: false);
        history.ShouldAllBe(x => x.ChangedByUserName == "Ana Capturadora");
    }
}
