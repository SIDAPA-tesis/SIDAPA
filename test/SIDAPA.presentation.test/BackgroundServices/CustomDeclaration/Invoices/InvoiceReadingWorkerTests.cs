using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.presentation.BackgroundServices.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.test.BackgroundServices.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="InvoiceReadingWorker"/>: lectura de facturas en segundo plano (HU-06 / SCRUM-73).</summary>
public class InvoiceReadingWorkerTests
{
    private static readonly UnreadInvoiceDocumentDto Sisley = new(31, 7, "2602004783.xml", "referencias/R-0007/2602004783.xml");
    private static readonly UnreadInvoiceDocumentDto Other = new(32, 7, "2602004788.xml", "referencias/R-0007/2602004788.xml");

    private readonly IInvoiceReadingService _reading = Substitute.For<IInvoiceReadingService>();
    private readonly IInvoiceStatusService _status = Substitute.For<IInvoiceStatusService>();
    private readonly ManualClock _clock = new();
    private readonly InvoiceReadingWorker _worker;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public InvoiceReadingWorkerTests()
    {
        var services = new ServiceCollection().AddSingleton(_reading).AddSingleton(_status).BuildServiceProvider();
        _worker = new InvoiceReadingWorker(services.GetRequiredService<IServiceScopeFactory>(), _clock,
            NullLogger<InvoiceReadingWorker>.Instance);
        _reading.GetPendingAsync(Arg.Any<CancellationToken>()).Returns([Sisley, Other]);
    }

    [Fact]
    public async Task ReadPendingInvoicesAsync_LeeCadaFacturaPendiente()
    {
        await _worker.ReadPendingInvoicesAsync(_ct);

        await _reading.Received(1).ReadAsync(Sisley, Arg.Any<CancellationToken>());
        await _reading.Received(1).ReadAsync(Other, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadPendingInvoicesAsync_UnaFacturaFalla_SigueConLasDemas()
    {
        _reading.ReadAsync(Sisley, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("lector caído"));

        await _worker.ReadPendingInvoicesAsync(_ct);

        await _reading.Received(1).ReadAsync(Other, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadPendingInvoicesAsync_FacturaQueFallo_NoSeReintentaAntesDelRetraso()
    {
        _reading.ReadAsync(Sisley, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("lector caído"));
        await _worker.ReadPendingInvoicesAsync(_ct);

        _clock.Advance(InvoiceReadingWorker.RetryDelay - TimeSpan.FromSeconds(1));
        await _worker.ReadPendingInvoicesAsync(_ct);

        await _reading.Received(1).ReadAsync(Sisley, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadPendingInvoicesAsync_FacturaQueFallo_SeReintentaAlCumplirseElRetraso()
    {
        _reading.ReadAsync(Sisley, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("lector caído"));
        await _worker.ReadPendingInvoicesAsync(_ct);

        _clock.Advance(InvoiceReadingWorker.RetryDelay);   // límite exacto: ya se reintenta
        await _worker.ReadPendingInvoicesAsync(_ct);

        await _reading.Received(2).ReadAsync(Sisley, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadPendingInvoicesAsync_LaConsultaDePendientesFalla_NoTumbaElWorker()
    {
        _reading.GetPendingAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("BD caída"));

        await Should.NotThrowAsync(() => _worker.ReadPendingInvoicesAsync(_ct));

        await _reading.DidNotReceiveWithAnyArgs().ReadAsync(default!, default);
    }

    [Fact]
    public async Task AdvanceReferenciasAsync_AvanzaLasReferenciasConTodoLeido()
    {
        await _worker.AdvanceReferenciasAsync(_ct);

        await _status.Received(1).AdvanceFullyReadAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdvanceReferenciasAsync_FallaLaBd_NoTumbaElWorker()
    {
        _status.AdvanceFullyReadAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("BD caída"));

        await Should.NotThrowAsync(() => _worker.AdvanceReferenciasAsync(_ct));
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 7, 15, 30, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan time) => _now += time;
    }
}
