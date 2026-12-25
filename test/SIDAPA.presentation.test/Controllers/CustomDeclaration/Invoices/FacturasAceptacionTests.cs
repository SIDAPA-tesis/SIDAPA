using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.External.CloudStorage;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.application.Interface;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.Core.Persistence;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.External.CloudStorage;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.test.Controllers.CustomDeclaration.Invoices;

/// <summary>
/// Procedimiento de aceptación de HU-07 (SCRUM-81) recorrido en pantalla, desde lo que manda el lector: aquí son reales la
/// vista, el controller, los servicios y las reglas. Que se guarde en PostgreSQL lo prueba InvoiceAcceptanceTests.
/// </summary>
public class FacturasAceptacionTests : IClassFixture<SidapaWebFactory>, IDisposable
{
    private const int DocumentId = 31;
    private const int ReferenciaId = 7;
    private const int UserId = 4;
    private const string DocumentoUrl = "/Facturas/Documento/31";
    private const string DifferenceWarning = "Los renglones suman 1,455.00 y el total de la factura es 1,460.00: diferencia de 5.00.";
    private static readonly UnreadInvoiceDocumentDto Document = new(DocumentId, ReferenciaId, "factura.xml", "referencias/7/factura.xml");

    private readonly WebApplicationFactory<Program> _app;
    private readonly InMemoryInvoices _facturas = new();
    private readonly InMemoryChanges _cambios = new();
    private readonly ITaxScanClient _lector = Substitute.For<ITaxScanClient>();
    private readonly IReferenciaRepository _referencias = Substitute.For<IReferenciaRepository>();
    private readonly string _sesion;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public FacturasAceptacionTests(SidapaWebFactory factory)
    {
        var bucket = Substitute.For<ICloudStorageService>();
        bucket.DownloadAsync(Document.BucketPath, Arg.Any<CancellationToken>())
            .Returns(_ => new CloudStorageDownloadResult(new MemoryStream(), "text/xml", 0));
        var notificaciones = Substitute.For<INotificationService>();
        notificaciones.GetRecentAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _referencias.LockStatusAsync(ReferenciaId, Arg.Any<CancellationToken>()).Returns(ReferenciaStatusEnum.FACTURA_LEIDA);
        _referencias.ChangeStatusAsync(default, default, default, default, default, default, default).ReturnsForAnyArgs(true);

        _sesion = $"{AuthCookie.Name}={factory.CreateToken(RolesEnum.CAPTURADOR, UserId).AccessToken}";
        _app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            Reemplazar<IInvoiceRepository>(s, _facturas);
            Reemplazar<IInvoiceChangeRepository>(s, _cambios);
            Reemplazar(s, _lector);
            Reemplazar(s, bucket);
            Reemplazar(s, _referencias);
            Reemplazar(s, notificaciones);
            Reemplazar(s, Substitute.For<IUnitOfWork>());
        }));
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task AbrirFacturaLeida_SoloLosDatosConBajaSeguridadSalenEnAmarillo()
    {
        await LeerAsync(Lectura());

        var html = await AbrirAsync(DocumentoUrl);

        // Cantidad se leyó con 85 %, el límite exacto: no se resalta. El precio, con 84.9 %, sí.
        EnAmarillo(html).ShouldBe([("FOB", "70"), ("Crema", "60"), ("125.50", "84.9")]);
        html.ShouldContain("""src="/Expedientes/Archivo/31" """.TrimEnd());   // la factura original, junto a los datos
    }

    [Fact]
    public async Task AbrirFacturaLeida_SinErrores_NoMuestraUnaAlertaDeErrorVacia()
    {
        await LeerAsync(Lectura());

        var html = await AbrirAsync(DocumentoUrl);

        html.ShouldNotContain("alert-danger");
    }

    [Fact]
    public async Task CorregirUnPrecio_SeGuardaRecalculaLosTotalesYRegistraQuienConElAntesYElDespues()
    {
        await LeerAsync(Lectura());
        var antes = await AbrirAsync(DocumentoUrl);
        antes.ShouldContain(DifferenceWarning);
        TextoDeLaTabla(antes).ShouldContain("Suma de los renglones 1,455.00");

        var despues = await EnviarAsync("/Facturas/Documento/31?renglon=1", "EditarRenglon", ("Edicion.PrecioUnitario", "126"));

        despues.ShouldContain("Renglón 1 guardado: su importe es 1,260.00 y los renglones suman 1,460.00.");
        var tabla = TextoDeLaTabla(despues);
        tabla.ShouldContain("126.00 1,260.00");
        tabla.ShouldContain("Suma de los renglones 1,460.00");
        tabla.ShouldContain("Total de la factura 1,460.00");
        tabla.ShouldContain("La suma coincide con el total");
        despues.ShouldNotContain(DifferenceWarning);
        EnAmarillo(despues).ShouldBe([("FOB", "70"), ("Crema", "60")]);   // lo corregido deja de ser dudoso; lo demás no

        // Solo el precio y su importe: enviar el formulario no altera lo que no se tocó.
        _cambios.Saved.Select(c => (c.InvoiceLineId, c.Field, c.OldValue, c.NewValue, c.ChangedByUserId)).ShouldBe(
        [
            ((int?)1, "precio_unitario", "125.5", "126", UserId),
            ((int?)1, "importe", "1255", "1260", UserId)
        ]);
    }

    [Fact]
    public async Task ConfirmarConObligatoriosVacios_NoLoPermiteSenalaCualesYAlCompletarlosSiConfirma()
    {
        var lectura = Lectura();
        await LeerAsync(lectura with { Incoterm = null, Lines = [lectura.Lines[0], lectura.Lines[1] with { Unit = null }] });

        var rechazada = await EnviarAsync(DocumentoUrl, "Confirmar");

        rechazada.ShouldContain("No se puede confirmar: faltan 2 datos obligatorios.");
        rechazada.ShouldContain("Datos generales: falta incoterm.");
        rechazada.ShouldContain("Renglón 2: falta unidad.");
        _facturas.Saved.IsConfirmed.ShouldBeFalse();
        await _referencias.DidNotReceiveWithAnyArgs().ChangeStatusAsync(default, default, default, default, default, default, default);

        // Por las mismas ligas "Completar" que ofrece el aviso.
        var ligas = Regex.Matches(rechazada, "class=\"alert-link\" href=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        ligas.Count.ShouldBe(2);
        await EnviarAsync(ligas[0], "EditarGenerales", ("EdicionGenerales.Incoterm", "FOB"));
        await EnviarAsync(ligas[1], "EditarRenglon", ("Edicion.Unidad", "6"));
        var confirmada = await EnviarAsync(DocumentoUrl, "Confirmar");

        confirmada.ShouldContain("Factura confirmada. La referencia pasó a Factura confirmada.");
        confirmada.ShouldContain(">Confirmada</span>");
        confirmada.ShouldNotContain(">Editar</a>");
        _facturas.Saved.IsConfirmed.ShouldBeTrue();
    }

    // Renglones: 1,255.00 + 200.00 = 1,455.00 contra un total de 1,460.00. El precio correcto del primero es 126.
    private static InvoiceReadResultDto Lectura() => new("XML", "F-1", new DateOnly(2026, 2, 12), "USD", "FOB",
        new SupplierDto("Proveedor de prueba", "TAX-1", "Paris", "FRA"), 1460m,
        [
            new InvoiceLineDto("SIS-101", "Crema", 10m, "6", 125.50m, 1255m, "FRA", 84.9m, new Dictionary<string, decimal>
            {
                [InvoiceReadField.Quantity] = 85m, [InvoiceReadField.UnitPrice] = 84.9m, [InvoiceReadField.Description] = 60m
            }),
            new InvoiceLineDto("SIS-102", "Perfume", 1m, "6", 200m, 200m, "FRA", 99m,
                new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 99m })
        ],
        [], new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70m, [InvoiceReadField.Total] = 100m });

    private async Task LeerAsync(InvoiceReadResultDto lectura)
    {
        _lector.ReadInvoiceAsync(Arg.Any<Stream>(), Document.FileName, Arg.Any<CancellationToken>()).Returns(lectura);
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IInvoiceReadingService>().ReadAsync(Document, _ct);
    }

    private async Task<string> AbrirAsync(string url) => WebUtility.HtmlDecode(await HtmlAsync(Navegador(), url));

    // Como el navegador: abre la página, cambia solo esos campos del formulario que pintó, lo envía y sigue la redirección.
    private async Task<string> EnviarAsync(string url, string accion, params (string Campo, string Valor)[] cambios)
    {
        var navegador = Navegador();
        var form = Regex.Match(await HtmlAsync(navegador, url), $"<form[^>]*action=\"([^\"]*/Facturas/{accion}/[^\"]*)\".*?</form>", RegexOptions.Singleline);
        form.Success.ShouldBeTrue($"{url} no ofrece el formulario {accion}");

        var campos = Campos(form.Value);
        foreach (var (campo, valor) in cambios)
        {
            campos.RemoveAll(c => c.Key == campo).ShouldBe(1, $"el formulario no tiene el campo {campo}");
            campos.Add(new(campo, valor));
        }

        var response = await navegador.PostAsync(WebUtility.HtmlDecode(form.Groups[1].Value), new FormUrlEncodedContent(campos), _ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(_ct));
    }

    private static List<KeyValuePair<string, string>> Campos(string form)
    {
        var campos = new List<KeyValuePair<string, string>>();
        foreach (Match input in Regex.Matches(form, "<input[^>]*>"))
            campos.Add(new(Atributo(input.Value, "name"), Atributo(input.Value, "value")));
        foreach (Match area in Regex.Matches(form, "(<textarea[^>]*>)(.*?)</textarea>", RegexOptions.Singleline))
            campos.Add(new(Atributo(area.Groups[1].Value, "name"), WebUtility.HtmlDecode(area.Groups[2].Value).TrimStart('\r', '\n')));
        foreach (Match select in Regex.Matches(form, "(<select[^>]*>)(.*?)</select>", RegexOptions.Singleline))
            campos.Add(new(Atributo(select.Groups[1].Value, "name"),
                Atributo(Regex.Match(select.Groups[2].Value, "<option[^>]*selected[^>]*>").Value, "value")));
        return campos;
    }

    private static string Atributo(string etiqueta, string nombre) =>
        WebUtility.HtmlDecode(Regex.Match(etiqueta, $"\\s{nombre}=\"([^\"]*)\"").Groups[1].Value);

    private static List<(string Texto, string Seguridad)> EnAmarillo(string html) =>
        Regex.Matches(html, "<mark[^>]*title=\"Seguridad de lectura: ([\\d.]+) %\">([^<]*)")
            .Select(m => (m.Groups[2].Value, m.Groups[1].Value)).ToList();

    private static string TextoDeLaTabla(string html)
    {
        var tabla = Regex.Match(html, "<table.*?</table>", RegexOptions.Singleline).Value;
        return Regex.Replace(Regex.Replace(tabla, "<[^>]+>", " "), "\\s+", " ");
    }

    private async Task<string> HtmlAsync(HttpClient navegador, string url)
    {
        var response = await navegador.GetAsync(url, _ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(_ct);
    }

    // CookieContainer propio: conserva la sesión, la cookie de antiforgery y el mensaje (TempData) entre páginas.
    private HttpClient Navegador()
    {
        var url = new Uri("https://localhost");
        var cookies = new CookieContainer();
        cookies.SetCookies(url, _sesion);
        var navegador = _app.CreateDefaultClient(url,
            new Microsoft.AspNetCore.Mvc.Testing.Handlers.RedirectHandler(),
            new Microsoft.AspNetCore.Mvc.Testing.Handlers.CookieContainerHandler(cookies));
        return navegador;
    }

    private static void Reemplazar<T>(IServiceCollection services, T doble) where T : class
    {
        services.RemoveAll<T>();
        services.AddSingleton(doble);
    }

    private sealed class InMemoryChanges : IInvoiceChangeRepository
    {
        public List<InvoiceChangeEntity> Saved { get; } = [];

        public Task AddRangeAsync(IReadOnlyCollection<InvoiceChangeEntity> changes, CancellationToken ct = default)
        {
            Saved.AddRange(changes);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<InvoiceChangeDto>> GetByInvoiceAsync(int invoiceId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    // Una sola factura, con las claves vigentes que usa Lectura().
    private sealed class InMemoryInvoices : IInvoiceRepository
    {
        private InvoiceEntity? _invoice;

        public InvoiceEntity Saved => _invoice.ShouldNotBeNull();

        public Task AddAsync(InvoiceEntity invoice, CancellationToken ct = default)
        {
            invoice.Id = 90;
            foreach (var (line, index) in invoice.Lines.Select((line, index) => (line, index)))
                (line.Id, line.InvoiceId) = (index + 1, invoice.Id);
            _invoice = invoice;
            return Task.CompletedTask;
        }

        public Task<int?> FindSupplierIdByTaxIdAsync(string taxId, CancellationToken ct = default) => Task.FromResult<int?>(null);

        public Task<CatalogCodesDto> FilterActiveCodesAsync(CatalogCodesDto codes, CancellationToken ct = default) => Task.FromResult(codes);

        public Task<InvoiceDocumentDto?> GetInvoiceDocumentAsync(int documentId, CancellationToken ct = default) =>
            Task.FromResult(documentId == DocumentId
                ? new InvoiceDocumentDto(DocumentId, Document.FileName, ReferenciaId, "R-000007")
                : null);

        public Task<InvoiceEntity?> GetByDocumentIdAsync(InvoiceKey invoice, CancellationToken ct = default) => Task.FromResult(_invoice);

        public Task<IReadOnlyList<DocumentInvoiceDto>> GetDocumentInvoicesAsync(int documentId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DocumentInvoiceDto>>([new DocumentInvoiceDto(Saved.Id, Saved.InvoiceNumber, Saved.IsConfirmed)]);

        public Task<InvoiceEntity?> GetForEditAsync(InvoiceKey invoice, CancellationToken ct = default) => Task.FromResult(_invoice);

        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default) =>
            Task.FromResult(new InvoiceLineOptionsDto([new CatalogOptionDto("6", "Pieza")], [new CatalogOptionDto("FRA", "Francia")]));

        public Task<InvoiceHeaderOptionsDto> GetHeaderOptionsAsync(CancellationToken ct = default) =>
            Task.FromResult(new InvoiceHeaderOptionsDto([new CatalogOptionDto("USD", "Dólar")], [new CatalogOptionDto("FOB", "Franco a bordo")]));

        public Task<InvoiceProgress> GetProgressAsync(int referenciaId, CancellationToken ct = default) =>
            Task.FromResult(new InvoiceProgress(1, 1, Saved.IsConfirmed ? 1 : 0));

        public Task<IReadOnlyList<UnreadInvoiceDocumentDto>> GetUnreadInvoiceDocumentsAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, InvoiceEntity>> GetLatestByFileNamesAsync(
            IReadOnlyCollection<string> fileNames, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<ReadReferenciaDto>> GetFullyReadReferenciasAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
