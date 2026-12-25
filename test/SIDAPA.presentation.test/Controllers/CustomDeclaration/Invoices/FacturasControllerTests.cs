using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.presentation.Controllers.Web.CustomDeclaration.Invoices;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.test.Controllers.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="FacturasController"/>: quién entra y qué se ve (HU-06 / SCRUM-75).</summary>
public class FacturasControllerTests(SidapaWebFactory factory) : IClassFixture<SidapaWebFactory>, IDisposable
{
    private const int DocumentId = 31;
    private const string DocumentoUrl = "/Facturas/Documento/31";
    private const string PrecisionUrl = "/Facturas/Precision";
    private const string DifferenceWarning =
        "Los renglones suman 3,184,137.51 y el total de la factura es 3,184,147.51: diferencia de 10.00.";
    private static readonly InvoiceDocumentDto Document = new(DocumentId, "prueba-2602004788.xml", 7, "R-000007");

    private readonly IInvoiceQueryService _facturas = Substitute.For<IInvoiceQueryService>();
    private readonly INotificationService _notificaciones = Substitute.For<INotificationService>();
    private readonly List<WebApplicationFactory<Program>> _apps = [];
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(DocumentoUrl)]
    [InlineData(PrecisionUrl)]
    public async Task Pantallas_Cliente_RedirigeAAccesoDenegado(string url)
    {
        var response = await ClientAs(RolesEnum.CLIENTE).GetAsync(url, _ct);

        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe("/Auth/Denied");
        _facturas.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(DocumentoUrl)]
    [InlineData(PrecisionUrl)]
    public async Task Pantallas_SinSesion_MandaAlLogin(string url)
    {
        var response = await ClientAs(null).GetAsync(url, _ct);

        response.Headers.Location.ShouldNotBeNull().ToString().ShouldContain("/Auth/Login");
    }

    [Fact]
    public async Task Documento_InexistenteODeOtroTipo_Regresa404()
    {
        _facturas.GetByDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns((ReadInvoiceDto?)null);

        var response = await ClientAs(RolesEnum.CAPTURADOR).GetAsync(DocumentoUrl, _ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Documento_SinLeer_LoDiceYOfreceActualizar()
    {
        GivenInvoice(null);

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldContain("todavía no se ha leído");
        html.ShouldContain("Actualizar");
    }

    [Fact]
    public async Task Documento_RenglonesQueNoSumanElTotal_MuestraElAvisoYLaDiferencia()
    {
        GivenInvoice(Invoice(total: 3_184_147.51m, difference: 10m, [DifferenceWarning]));

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldContain(DifferenceWarning);
        html.ShouldContain("3,184,137.51</td>");
        html.ShouldContain("10.00</td>");
        html.ShouldNotContain("La suma coincide con el total");
    }

    [Fact]
    public async Task Documento_LaSumaCoincide_LoDiceSinAvisos()
    {
        GivenInvoice(Invoice(total: 3_184_137.51m, difference: 0m, []));

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldContain("La suma coincide con el total");
        html.ShouldNotContain("Revisa estos datos");
    }

    [Fact]
    public async Task Documento_DatosConBajaSeguridad_SeResaltanEnAmarilloConSuPorcentaje()
    {
        var invoice = Invoice(total: 3_184_137.51m, difference: 0m, []);
        GivenInvoice(invoice with
        {
            LowConfidence = new Dictionary<string, decimal> { [InvoiceReadField.Incoterm] = 70m },
            Lines = [invoice.Lines[0] with { LowConfidence = new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62.5m } }]
        });

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldContain("En amarillo</mark>: datos leídos con seguridad menor a 85 %");
        html.ShouldContain("""<mark class="rounded px-1" title="Seguridad de lectura: 70 %">FOB""");
        html.ShouldContain("""<mark class="rounded px-1" title="Seguridad de lectura: 62.5 %">3,184,137.51""");
        html.ShouldContain("(baja seguridad de lectura: 62.5 %)");
        Regex.Matches(html, "<mark ").Count.ShouldBe(3);   // la leyenda + los dos datos
    }

    [Fact]
    public async Task Documento_SinDatosDudosos_NoResaltaNadaNiMuestraLaLeyenda()
    {
        GivenInvoice(Invoice(total: 3_184_137.51m, difference: 0m, []));

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldNotContain("<mark");
        html.ShouldNotContain("En amarillo");
    }

    [Fact]
    public async Task Documento_Leida_MuestraLaFacturaOriginalJuntoALosDatos()
    {
        GivenInvoice(Invoice(total: 3_184_137.51m, difference: 0m, []));

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldContain($"""src="/Expedientes/Archivo/{DocumentId}" """.TrimEnd());
        html.ShouldContain("Factura original");
    }

    /// <summary>SCRUM-84.</summary>
    [Fact]
    public async Task Documento_RenglonDelLayout_MuestraDebajoLoQueSeLeUnioYSuLn()
    {
        var invoice = Invoice(total: 3_184_137.51m, difference: 0m, []);
        GivenInvoice(invoice with
        {
            Lines =
            [
                invoice.Lines[0] with
                {
                    LayoutLineNumber = 10,
                    Identificadores = [new InvoiceLineIdentificadorDto("TL", "EMU", null, null)],
                    Series = [new InvoiceLineSeriesDto("HP", "X", "Y", "SN-1"), new InvoiceLineSeriesDto("HP", "X", "Y", "SN-2")]
                },
                invoice.Lines[0] with { Id = 6, Number = 2, LayoutLineNumber = 2 }
            ]
        });

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldContain("LN 10</span>");
        html.ShouldNotContain("LN 2</span>");
        // Entre su renglón y el siguiente: ahí se lee como parte del primero.
        var debajo = Regex.Match(html, "id=\"renglon-5\".*?id=\"renglon-6\"", RegexOptions.Singleline).Value;
        debajo.ShouldContain("1 identificador y 2 series<span class=\"visually-hidden\"> del renglón 1</span>");
        debajo.ShouldContain("EMU</td>");
        debajo.ShouldContain("SN-2</td>");
        debajo.ShouldNotContain("Permisos</caption>");
        Regex.Matches(html, "<details").Count.ShouldBe(1);
    }

    [Fact]
    public async Task Documento_FacturaXml_NoMuestraLnNiDatosUnidos()
    {
        GivenInvoice(Invoice(total: 3_184_137.51m, difference: 0m, []));

        var html = await HtmlAsync(DocumentoUrl);

        html.ShouldNotContain("<details");
        html.ShouldNotContain("rowspan");
        html.ShouldNotContain(">LN ");
    }

    [Fact]
    public async Task Precision_UnCampoMalYUnaFacturaSinLeer_MuestraElPorcentajeYElDetalle()
    {
        _facturas.GetAccuracyAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new InvoiceAccuracyItemDto("prueba-1.xml", DocumentId,
                new InvoiceAccuracy(20, [new FieldMismatch(2, "cantidad", "10", null)])),
            new InvoiceAccuracyItemDto("prueba-2.xml", null, null)
        ]);

        var html = await HtmlAsync(PrecisionUrl);

        html.ShouldContain("95.0 %");
        html.ShouldContain("19 de 20, en 1 de 2 facturas");
        html.ShouldContain("Renglón 2, Cantidad:");
        html.ShouldContain("se esperaba «10» y se leyó «vacío»");
        html.ShouldContain("Sin leer");
    }

    public void Dispose()
    {
        foreach (var app in _apps)
            app.Dispose();
    }

    private void GivenInvoice(InvoiceDetailDto? invoice) =>
        _facturas.GetByDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(new ReadInvoiceDto(Document, invoice));

    private static InvoiceDetailDto Invoice(decimal total, decimal difference, IReadOnlyList<string> warnings) =>
        new("A2602004788", new DateOnly(2026, 2, 12), "USD", "FOB", total, "XML",
            new InvoiceDetailSupplierDto("SISLEY MEXICO SA DE CV", "SIS900101AB1", null, "MEX"),
            [new InvoiceDetailLineDto(5, 1, "SIS-101", "Perfume", 1m, "6", 3_184_137.51m, 3_184_137.51m, null)],
            3_184_137.51m, difference, warnings);

    private async Task<string> HtmlAsync(string url)
    {
        var response = await ClientAs(RolesEnum.CAPTURADOR).GetAsync(url, _ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(_ct));
    }

    private HttpClient ClientAs(RolesEnum? role)
    {
        _notificaciones.GetRecentAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IInvoiceQueryService>();
            s.AddSingleton(_facturas);
            s.RemoveAll<INotificationService>();
            s.AddSingleton(_notificaciones);
        }));
        _apps.Add(app);

        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
        if (role is { } r)
            client.DefaultRequestHeaders.Add("Cookie", $"{AuthCookie.Name}={factory.CreateToken(r).AccessToken}");
        return client;
    }
}
