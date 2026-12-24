using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.BackgroundServices.CustomDeclaration.Invoices;

/// <summary>
/// Lee en segundo plano las facturas que llegan al expediente (HU-06 / SCRUM-73): subir el aviso no espera al lector.
/// Revisa la BD en cada vuelta, así que una factura que llegó mientras la app estaba abajo también se lee.
/// </summary>
public sealed class InvoiceReadingWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<InvoiceReadingWorker> logger) : BackgroundService
{
    // HU-06 pide los datos de la factura en menos de un minuto.
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    // Un documento que falló (lector caído, XML que no es CFDI) se vuelve a intentar hasta después de este tiempo.
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(15);

    private readonly Dictionary<int, DateTimeOffset> _retryAfterByDocumentId = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval, clock);
        do
        {
            await ReadPendingInvoicesAsync(stoppingToken);
            await AdvanceReferenciasAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task ReadPendingInvoicesAsync(CancellationToken ct)
    {
        IReadOnlyList<UnreadInvoiceDocumentDto> pending;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            pending = await scope.ServiceProvider.GetRequiredService<IInvoiceReadingService>().GetPendingAsync(ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "No se pudieron consultar las facturas pendientes de leer.");
            return;
        }

        foreach (var document in pending.Where(IsDue))
            await ReadAsync(document, ct);
    }

    private bool IsDue(UnreadInvoiceDocumentDto document) =>
        !_retryAfterByDocumentId.TryGetValue(document.DocumentId, out var retryAfter) || clock.GetUtcNow() >= retryAfter;

    // En cada vuelta y no al terminar de leer: la factura suele leerse antes de que el expediente esté completo.
    public async Task AdvanceReferenciasAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var advanced = await scope.ServiceProvider.GetRequiredService<IInvoiceStatusService>().AdvanceFullyReadAsync(ct);
            if (advanced > 0)
                logger.LogInformation("{Count} referencias pasaron a Factura leída.", advanced);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "No se pudo actualizar el estatus de las referencias con facturas leídas.");
        }
    }

    // Cada documento en su propio scope: si uno deja el DbContext en mal estado, no arrastra a los demás.
    private async Task ReadAsync(UnreadInvoiceDocumentDto document, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IInvoiceReadingService>().ReadAsync(document, ct);
            _retryAfterByDocumentId.Remove(document.DocumentId);
            logger.LogInformation("Factura leída del documento {DocumentId} ({FileName}).", document.DocumentId, document.FileName);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            _retryAfterByDocumentId[document.DocumentId] = clock.GetUtcNow() + RetryDelay;
            logger.LogError(error, "No se pudo leer la factura del documento {DocumentId} ({FileName}).",
                document.DocumentId, document.FileName);
        }
    }
}
