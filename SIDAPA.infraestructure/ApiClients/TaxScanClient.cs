using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface;
using SIDAPA.domain.Exceptions.CustomDeclaration;

namespace SIDAPA.infraestructure.ApiClients;

/// <summary>
/// Llama por HTTP al lector en Python (FastAPI). Contrato: POST /invoices/read y POST /layouts/read
/// </summary>
public class TaxScanClient(HttpClient httpClient) : ITaxScanClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<InvoiceReadResultDto> ReadInvoiceAsync(Stream file, string fileName, CancellationToken ct)
    {
        using var content = FileForm(file, fileName);
        using var response = await httpClient.PostAsync("invoices/read", content, ct);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"The reader returned {(int)response.StatusCode} for '{fileName}': {body}");
        }

        return await response.Content.ReadFromJsonAsync<InvoiceReadResultDto>(JsonOptions, ct)
               ?? throw new InvalidOperationException($"The reader returned an empty response for '{fileName}'.");
    }

    public async Task<LayoutReadResultDto> ReadLayoutAsync(Stream file, string fileName, CancellationToken ct)
    {
        using var content = FileForm(file, fileName);
        using var response = await PostLayoutAsync(content, ct);

        if (response.StatusCode is HttpStatusCode.UnsupportedMediaType or HttpStatusCode.UnprocessableEntity)
        {
            var error = await response.Content.ReadFromJsonAsync<ReaderError>(JsonOptions, ct);
            throw new InvoiceLayoutUnreadableException(error?.Detail ?? "No se pudo leer el archivo.");
        }
        if (!response.IsSuccessStatusCode)
            throw new InvoiceReaderUnavailableException();

        return await response.Content.ReadFromJsonAsync<LayoutReadResultDto>(JsonOptions, ct)
               ?? throw new InvalidOperationException($"The reader returned an empty response for '{fileName}'.");
    }

    private async Task<HttpResponseMessage> PostLayoutAsync(HttpContent content, CancellationToken ct)
    {
        try
        {
            return await httpClient.PostAsync("layouts/read", content, ct);
        }
        // Un timeout de HttpClient también llega como cancelación, pero no la pidió el usuario.
        catch (Exception error) when (error is HttpRequestException
                                      || (error is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new InvoiceReaderUnavailableException();
        }
    }

    private static MultipartFormDataContent FileForm(Stream file, string fileName)
    {
        var fileContent = new StreamContent(file);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(GetContentType(fileName));
        return new MultipartFormDataContent { { fileContent, "file", fileName } };
    }

    private sealed record ReaderError(string? Detail);

    private static string GetContentType(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf"  => "application/pdf",
            ".xml"  => "application/xml",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".xls"  => "application/vnd.ms-excel",
            _       => "application/octet-stream"
        };
}