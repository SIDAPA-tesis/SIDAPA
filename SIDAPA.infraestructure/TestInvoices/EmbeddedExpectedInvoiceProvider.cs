using System.Text.Json;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;

namespace SIDAPA.infraestructure.TestInvoices;

/// <summary>
/// Valores esperados del juego de prueba (los XML están en test/TestInvoices). Se escribieron desde la factura, no desde
/// la salida del lector: copiarla daría 100 % siempre.
/// </summary>
public class EmbeddedExpectedInvoiceProvider : IExpectedInvoiceProvider
{
    private const string ResourceName = "expected-invoices.json";

    private readonly Lazy<IReadOnlyList<ExpectedInvoiceDto>> _invoices = new(Load);

    public IReadOnlyList<ExpectedInvoiceDto> GetAll() => _invoices.Value;

    private static IReadOnlyList<ExpectedInvoiceDto> Load()
    {
        using var stream = typeof(EmbeddedExpectedInvoiceProvider).Assembly.GetManifestResourceStream(ResourceName)
                           ?? throw new InvalidOperationException($"Falta el recurso embebido '{ResourceName}'.");
        return JsonSerializer.Deserialize<List<ExpectedInvoiceDto>>(stream, JsonSerializerOptions.Web)
               ?? throw new InvalidOperationException($"'{ResourceName}' está vacío.");
    }
}
