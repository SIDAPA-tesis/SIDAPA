using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface;

public interface ITaxScanClient
{
    Task<InvoiceReadResultDto> ReadInvoiceAsync(Stream file, string fileName, CancellationToken ct);

    /// <summary>
    /// Lee el layout de Excel. A diferencia de <see cref="ReadInvoiceAsync"/>, lo pide un usuario en pantalla: si el archivo
    /// no se puede leer o el lector no responde, lanza una <c>DomainException</c> con el motivo.
    /// </summary>
    Task<LayoutReadResultDto> ReadLayoutAsync(Stream file, string fileName, CancellationToken ct);
}