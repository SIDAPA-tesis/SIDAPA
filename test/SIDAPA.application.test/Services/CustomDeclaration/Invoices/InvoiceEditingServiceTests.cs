using NSubstitute.ExceptionExtensions;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.application.test.Fakes;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.test.Services.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceEditingService"/>: corregir renglones y confirmar la factura (HU-07 / SCRUM-78).</summary>
public class InvoiceEditingServiceTests
{
    private const int DocumentId = 31;
    private const int ReferenciaId = 7;
    private const int UserId = 4;
    private const string DifferenceWarning = "Los renglones suman 1,455.00 y el total de la factura es 1,460.00: diferencia de 5.00.";
    private const string OtherWarning = "No se encontró el incoterm.";

    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly FakeReferenciaRepository _referencias = new();
    private readonly FakeInvoiceChangeRepository _changes = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly InvoiceEntity _invoice = Invoice();
    private readonly InvoiceEditingService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public InvoiceEditingServiceTests()
    {
        var clock = new FixedTimeProvider();
        _service = new InvoiceEditingService(_invoices, _referencias, new InvoiceChangeService(_changes, clock),
            new InvoiceStatusService(_invoices, _referencias, _unitOfWork, clock), _unitOfWork);

        _referencias.Seed(new ReferenciaEntity { Id = ReferenciaId, StatusId = (short)ReferenciaStatusEnum.FACTURA_LEIDA });
        _invoices.GetInvoiceDocumentAsync(DocumentId, Arg.Any<CancellationToken>())
            .Returns(new InvoiceDocumentDto(DocumentId, "factura.xml", ReferenciaId, "R-000007"));
        _invoices.GetForEditAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(_invoice);
        _invoices.GetProgressAsync(ReferenciaId, Arg.Any<CancellationToken>())
            .Returns(_ => new InvoiceProgress(1, 1, _invoice.IsConfirmed ? 1 : 0));
        _invoices.FilterActiveCodesAsync(Arg.Any<CatalogCodesDto>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var requested = call.Arg<CatalogCodesDto>();
            return requested with
            {
                Units = requested.Units.Intersect(["6", "1"]).ToHashSet(),
                Countries = requested.Countries.Intersect(["FRA", "MEX"]).ToHashSet()
            };
        });
    }

    private InvoiceLineEntity FirstLine => _invoice.Lines.Single(line => line.Id == 1);

    [Fact]
    public async Task UpdateLineAsync_CorrigeElPrecio_RecalculaImporteYSumaYRegistraAntesYDespues()
    {
        var result = await _service.UpdateLineAsync(Edit() with { UnitPrice = 126m }, UserId, _ct);

        result.ShouldBe(new UpdatedInvoiceLineDto(1, 2, 1260m, 1460m));
        (FirstLine.UnitPrice, FirstLine.Amount).ShouldBe((126m, 1260m));
        _changes.Saved.Select(c => (c.InvoiceLineId, c.Field, c.OldValue, c.NewValue, c.ChangedByUserId)).ShouldBe(
        [
            ((int?)1, "precio_unitario", "125.5", "126", UserId),
            ((int?)1, "importe", "1255", "1260", UserId)
        ]);
        (_unitOfWork.Committed, _unitOfWork.RolledBack).ShouldBe((1, 0));
    }

    [Fact]
    public async Task UpdateLineAsync_LaSumaYaCoincide_QuitaElAvisoDeDiferenciaYConservaLosDemas()
    {
        await _service.UpdateLineAsync(Edit() with { UnitPrice = 126m }, UserId, _ct);

        _invoice.ReadWarnings.ShouldBe([OtherWarning]);
        _invoice.ValueInCurrency.ShouldBe(1460m);   // el total de la factura original no se toca
    }

    [Fact]
    public async Task UpdateLineAsync_LaDiferenciaCambia_ReemplazaElAvisoEnVezDeAcumularlo()
    {
        await _service.UpdateLineAsync(Edit() with { UnitPrice = 127m }, UserId, _ct);

        _invoice.ReadWarnings.ShouldBe(
            [OtherWarning, "Los renglones suman 1,470.00 y el total de la factura es 1,460.00: diferencia de 10.00."]);
    }

    [Fact]
    public async Task UpdateLineAsync_DatoCorregido_DejaDeSerDudosoPeroLosDemasNo()
    {
        await _service.UpdateLineAsync(Edit() with { UnitPrice = 126m }, UserId, _ct);

        FirstLine.FieldConfidence.Keys.ShouldBe([InvoiceReadField.Quantity]);
    }

    [Fact]
    public async Task UpdateLineAsync_SoloLaDescripcion_NoMueveElImporteLeido()
    {
        FirstLine.Amount = 1255.01m;   // redondeo propio de la factura

        await _service.UpdateLineAsync(Edit() with { Description = "Crema hidratante 50 ml" }, UserId, _ct);

        FirstLine.Amount.ShouldBe(1255.01m);
        _changes.Saved.ShouldHaveSingleItem().Field.ShouldBe("descripcion");
    }

    [Fact]
    public async Task UpdateLineAsync_SinCambios_NoRegistraNada()
    {
        FirstLine.Description = "Crema\nhidratante";

        // El navegador regresa los saltos de línea como CRLF.
        var result = await _service.UpdateLineAsync(Edit() with { Description = "Crema\r\nhidratante" }, UserId, _ct);

        result.ChangedFields.ShouldBe(0);
        _changes.SaveCalls.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateLineAsync_OpcionalesVacios_LosGuardaComoNull()
    {
        await _service.UpdateLineAsync(Edit() with { Description = " ", OriginCountryCode = "" }, UserId, _ct);

        (FirstLine.Description, FirstLine.OriginCountryCode).ShouldBe((null, null));
    }

    [Theory]
    [InlineData("99", "FRA", "unidad de medida")]
    [InlineData("6", "ZZZ", "país de origen")]
    public async Task UpdateLineAsync_ClaveNoVigente_LaRechazaSinGuardar(string unit, string country, string field)
    {
        var error = await Should.ThrowAsync<InvalidInvoiceLineException>(() =>
            _service.UpdateLineAsync(Edit() with { UnitCode = unit, OriginCountryCode = country }, UserId, _ct));

        error.Message.ShouldContain(field);
        await ShouldNotHaveSavedAsync();
    }

    [Fact]
    public async Task UpdateLineAsync_CantidadCero_LaRechazaSinGuardar()
    {
        await Should.ThrowAsync<InvalidInvoiceLineException>(() =>
            _service.UpdateLineAsync(Edit() with { Quantity = 0m }, UserId, _ct));

        await ShouldNotHaveSavedAsync();
    }

    [Fact]
    public async Task UpdateLineAsync_RenglonDeOtraFactura_LoRechaza()
    {
        await Should.ThrowAsync<InvoiceLineNotFoundException>(() =>
            _service.UpdateLineAsync(Edit() with { LineId = 999 }, UserId, _ct));

        await ShouldNotHaveSavedAsync();
    }

    [Fact]
    public async Task UpdateLineAsync_FacturaYaConfirmada_LaRechaza()
    {
        _invoice.IsConfirmed = true;

        await Should.ThrowAsync<InvoiceAlreadyConfirmedException>(() => _service.UpdateLineAsync(Edit(), UserId, _ct));

        await ShouldNotHaveSavedAsync();
    }

    [Fact]
    public async Task UpdateLineAsync_DocumentoSinFacturaLeida_LoDice()
    {
        _invoices.GetForEditAsync(DocumentId, Arg.Any<CancellationToken>()).Returns((InvoiceEntity?)null);

        await Should.ThrowAsync<InvoiceNotFoundException>(() => _service.UpdateLineAsync(Edit(), UserId, _ct));
    }

    [Fact]
    public async Task UpdateLineAsync_FallaAlGuardar_NoConfirmaLaTransaccion()
    {
        _invoices.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("BD caída"));

        await Should.ThrowAsync<InvalidOperationException>(() =>
            _service.UpdateLineAsync(Edit() with { UnitPrice = 126m }, UserId, _ct));

        (_unitOfWork.Committed, _unitOfWork.RolledBack).ShouldBe((0, 1));
    }

    [Fact]
    public async Task ConfirmAsync_UltimaFactura_LaConfirmaYMueveLaReferencia()
    {
        var status = await _service.ConfirmAsync(DocumentId, UserId, _ct);

        status.ShouldBe(ReferenciaStatusEnum.FACTURA_CONFIRMADA);
        _invoice.IsConfirmed.ShouldBeTrue();
        _referencias.Changes.ShouldBe([(ReferenciaStatusEnum.FACTURA_LEIDA, ReferenciaStatusEnum.FACTURA_CONFIRMADA, UserId)]);
        _unitOfWork.Committed.ShouldBe(1);
    }

    [Fact]
    public async Task ConfirmAsync_QuedaOtraSinConfirmar_NoMueveLaReferencia()
    {
        _invoices.GetProgressAsync(ReferenciaId, Arg.Any<CancellationToken>()).Returns(new InvoiceProgress(2, 2, 1));

        (await _service.ConfirmAsync(DocumentId, UserId, _ct)).ShouldBeNull();

        _invoice.IsConfirmed.ShouldBeTrue();
        _referencias.Changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task ConfirmAsync_ObligatorioVacio_NoLaConfirma()
    {
        FirstLine.UnitCode = null;

        await Should.ThrowAsync<InvoiceIncompleteException>(() => _service.ConfirmAsync(DocumentId, UserId, _ct));

        _invoice.IsConfirmed.ShouldBeFalse();
        await ShouldNotHaveSavedAsync();
    }

    [Fact]
    public async Task ConfirmAsync_YaConfirmada_LoDice()
    {
        _invoice.IsConfirmed = true;

        await Should.ThrowAsync<InvoiceAlreadyConfirmedException>(() => _service.ConfirmAsync(DocumentId, UserId, _ct));
    }

    private async Task ShouldNotHaveSavedAsync()
    {
        await _invoices.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _changes.Saved.ShouldBeEmpty();
        _unitOfWork.Committed.ShouldBe(0);
    }

    private static UpdateInvoiceLineDto Edit() => new(DocumentId, 1, 10m, "6", 125.50m, "Crema hidratante", "FRA", null);

    private static InvoiceEntity Invoice() => new()
    {
        Id = 90,
        DocumentId = DocumentId,
        ReferenciaId = ReferenciaId,
        ReadSource = "XML",
        ValueInCurrency = 1460m,
        ReadWarnings = [OtherWarning, DifferenceWarning],
        Lines = new List<InvoiceLineEntity>
        {
            new() { Id = 2, InvoiceId = 90, Quantity = 1m, UnitCode = "6", UnitPrice = 200m, Amount = 200m },
            new()
            {
                Id = 1, InvoiceId = 90, Description = "Crema hidratante", Quantity = 10m, UnitCode = "6", UnitPrice = 125.5m,
                Amount = 1255m, OriginCountryCode = "FRA",
                FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62m, [InvoiceReadField.Quantity] = 70m }
            }
        }
    };
}
