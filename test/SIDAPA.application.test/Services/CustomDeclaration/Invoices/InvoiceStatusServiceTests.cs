using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.application.test.Fakes;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;
using static SIDAPA.domain.Enums.Core.ReferenciaStatusEnum;

namespace SIDAPA.application.test.Services.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceStatusService"/>: Factura leída y Factura confirmada (HU-06, HU-07 / SCRUM-78).</summary>
public class InvoiceStatusServiceTests
{
    private const int ReferenciaId = 7;
    private const int CapturadorId = 4;

    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly FakeReferenciaRepository _referencias = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly InvoiceStatusService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public InvoiceStatusServiceTests()
    {
        _service = new InvoiceStatusService(_invoices, _referencias, _unitOfWork, new FixedTimeProvider());
        _referencias.Seed(new ReferenciaEntity { Id = ReferenciaId, StatusId = (short)EXPEDIENTE_COMPLETO });
        _invoices.GetFullyReadReferenciasAsync(Arg.Any<CancellationToken>()).Returns([new ReadReferenciaDto(ReferenciaId, CapturadorId)]);
    }

    [Fact]
    public async Task AdvanceFullyReadAsync_FacturasLeidas_PasaAFacturaLeidaANombreDelCapturador()
    {
        GivenProgress(new InvoiceProgress(2, 2, 0));

        (await _service.AdvanceFullyReadAsync(_ct)).ShouldBe(1);

        _referencias.Changes.ShouldBe([(EXPEDIENTE_COMPLETO, FACTURA_LEIDA, CapturadorId)]);
        _unitOfWork.Committed.ShouldBe(1);
    }

    [Fact]
    public async Task AdvanceFullyReadAsync_YaSeHabianConfirmado_PasaPorLosDosEstatus()
    {
        // Se puede confirmar mientras el expediente sigue en revisión: al completarse no debe quedarse en Factura leída.
        GivenProgress(new InvoiceProgress(1, 1, 1));

        await _service.AdvanceFullyReadAsync(_ct);

        _referencias.Changes.Select(change => change.To).ShouldBe([FACTURA_LEIDA, FACTURA_CONFIRMADA]);
    }

    [Fact]
    public async Task AdvanceAsync_LlegoOtraFacturaSinLeer_NoCambia()
    {
        GivenProgress(new InvoiceProgress(2, 1, 0));

        (await _service.AdvanceAsync(ReferenciaId, CapturadorId, _ct)).ShouldBeNull();

        _referencias.Changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task AdvanceAsync_OtroUsuarioLaCambioAlMismoTiempo_NoSeQuedaIntentando()
    {
        GivenProgress(new InvoiceProgress(1, 1, 1));
        _referencias.SimulateConcurrentChange = true;

        (await _service.AdvanceAsync(ReferenciaId, CapturadorId, _ct)).ShouldBeNull();
    }

    [Fact]
    public async Task AdvanceAsync_ReferenciaInexistente_NoHaceNada() =>
        (await _service.AdvanceAsync(999, CapturadorId, _ct)).ShouldBeNull();

    private void GivenProgress(InvoiceProgress progress) =>
        _invoices.GetProgressAsync(ReferenciaId, Arg.Any<CancellationToken>()).Returns(progress);
}
