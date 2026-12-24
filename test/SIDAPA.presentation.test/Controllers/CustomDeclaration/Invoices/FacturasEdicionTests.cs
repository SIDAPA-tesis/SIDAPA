using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute.ExceptionExtensions;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.presentation.Controllers.Web.CustomDeclaration.Invoices;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.test.Controllers.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="FacturasController"/>: corregir renglones y confirmar la factura (HU-07 / SCRUM-78).</summary>
public class FacturasEdicionTests : IClassFixture<SidapaWebFactory>, IDisposable
{
    private const int DocumentId = 31;
    private const int LineId = 5;
    private const int UserId = 4;
    private const string DocumentoUrl = "/Facturas/Documento/31";
    private const string FormularioUrl = "/Facturas/Documento/31?renglon=5";
    private const string EditarUrl = "/Facturas/EditarRenglon/31?renglon=5";
    private const string ConfirmarUrl = "/Facturas/Confirmar/31";

    private readonly SidapaWebFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly IInvoiceQueryService _facturas = Substitute.For<IInvoiceQueryService>();
    private readonly IInvoiceEditingService _edicion = Substitute.For<IInvoiceEditingService>();
    private readonly INotificationService _notificaciones = Substitute.For<INotificationService>();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public FacturasEdicionTests(SidapaWebFactory factory)
    {
        _factory = factory;
        _notificaciones.GetRecentAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _edicion.GetLineOptionsAsync(Arg.Any<CancellationToken>()).Returns(new InvoiceLineOptionsDto(
            [new CatalogOptionDto("6", "Pieza"), new CatalogOptionDto("1", "Kilo")], [new CatalogOptionDto("FRA", "Francia")]));
        GivenInvoice(Invoice());
        _app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IInvoiceQueryService>();
            s.AddSingleton(_facturas);
            s.RemoveAll<IInvoiceEditingService>();
            s.AddSingleton(_edicion);
            s.RemoveAll<INotificationService>();
            s.AddSingleton(_notificaciones);
        }));
    }

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData(EditarUrl, RolesEnum.GLOSADOR)]
    [InlineData(EditarUrl, RolesEnum.CLIENTE)]
    [InlineData(ConfirmarUrl, RolesEnum.GLOSADOR)]
    [InlineData(ConfirmarUrl, RolesEnum.CLIENTE)]
    public async Task Post_RolSinPermisoDeCaptura_RedirigeAAccesoDenegado(string url, RolesEnum role)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent([]) };
        request.Headers.Add("Cookie", Session(role));

        var response = await Client().SendAsync(request, _ct);

        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe("/Auth/Denied");
        _edicion.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Documento_Glosador_LoVeSinPoderEditarAunqueLoPidaEnLaUrl()
    {
        var html = await HtmlAsync(FormularioUrl, RolesEnum.GLOSADOR);

        html.ShouldContain("SIS-101");
        html.ShouldNotContain("Guardar renglón");
        html.ShouldNotContain("Confirmar factura");
    }

    [Fact]
    public async Task Documento_YaConfirmada_LoDiceYNoOfreceEditar()
    {
        GivenInvoice(Invoice() with { IsConfirmed = true });

        var html = await HtmlAsync(FormularioUrl);

        html.ShouldContain(">Confirmada</span>");
        html.ShouldNotContain("Guardar renglón");
        html.ShouldNotContain("Confirmar factura");
    }

    [Fact]
    public async Task Documento_RenglonAbierto_TraeLoLeidoYLosDudososEnAmarillo()
    {
        var html = await HtmlAsync(FormularioUrl);

        Input(html, "Edicion.Cantidad").ShouldContain("value=\"10\"");
        Input(html, "Edicion.PrecioUnitario").ShouldContain("value=\"125.5\"");
        Input(html, "Edicion.PrecioUnitario").ShouldContain("bg-warning-subtle");
        Input(html, "Edicion.Cantidad").ShouldNotContain("bg-warning-subtle");
        html.ShouldContain("Seguridad de lectura: 62.5 %");
        html.ShouldContain("<option selected=\"selected\" value=\"6\">Pieza (6)</option>");
        // Le dice al servidor que lea el número con punto aunque su idioma use coma.
        Regex.Matches(html, "name=\"__Invariant\"").Count.ShouldBe(3);
    }

    [Fact]
    public async Task Documento_RenglonDeOtraFactura_NoAbreElFormulario()
    {
        var html = await HtmlAsync("/Facturas/Documento/31?renglon=999");

        html.ShouldNotContain("Guardar renglón");
    }

    [Fact]
    public async Task EditarRenglon_Valido_GuardaYRegresaALaFacturaConElResultado()
    {
        _edicion.UpdateLineAsync(Arg.Any<UpdateInvoiceLineDto>(), UserId, Arg.Any<CancellationToken>())
            .Returns(new UpdatedInvoiceLineDto(1, 2, 1260m, 1260m));

        var response = await PostAsync(FormularioUrl, EditarUrl, Campos(precio: "126.5"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe(DocumentoUrl + "#renglones");
        await _edicion.Received(1).UpdateLineAsync(
            new UpdateInvoiceLineDto(DocumentId, LineId, 10m, "6", 126.5m, "Crema", null, 2.25m), UserId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("", "125.5", "6", "Escribe la cantidad.")]
    [InlineData("10", "", "6", "Escribe el precio unitario.")]
    [InlineData("10", "125.5", "", "Elige la unidad de medida.")]
    public async Task EditarRenglon_ObligatorioVacio_LoSenalaSinGuardar(string cantidad, string precio, string unidad, string mensaje)
    {
        var html = await PostHtmlAsync(FormularioUrl, EditarUrl, Campos(cantidad, precio, unidad));

        html.ShouldContain(mensaje);
        await _edicion.DidNotReceiveWithAnyArgs().UpdateLineAsync(default!, default, default);
    }

    [Fact]
    public async Task EditarRenglon_ElServicioLoRechaza_MuestraElMotivoYConservaLoEscrito()
    {
        _edicion.UpdateLineAsync(Arg.Any<UpdateInvoiceLineDto>(), UserId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidInvoiceLineException("La cantidad acepta hasta 3 decimales."));

        var html = await PostHtmlAsync(FormularioUrl, EditarUrl, Campos(cantidad: "10.12345"));

        html.ShouldContain("La cantidad acepta hasta 3 decimales.");
        Input(html, "Edicion.Cantidad").ShouldContain("value=\"10.12345\"");
    }

    [Fact]
    public async Task EditarRenglon_SinFormulario_Regresa400()
    {
        var response = await PostAsync(FormularioUrl, "/Facturas/EditarRenglon/31", []);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Confirmar_FaltaUnObligatorio_SenalaCualYLigaASuEdicion()
    {
        GivenInvoice(Invoice() with { MissingFields = [new MissingLineField(1, "clave_unidad")] });
        _edicion.ConfirmAsync(DocumentId, UserId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvoiceIncompleteException("falta 1 dato obligatorio"));

        var html = await PostHtmlAsync(DocumentoUrl, ConfirmarUrl, []);

        html.ShouldContain("No se puede confirmar: falta 1 dato obligatorio.");
        html.ShouldContain("Renglón 1: falta unidad.");
        html.ShouldContain("href=\"/Facturas/Documento/31?renglon=5#renglon-5\"");
        Regex.Matches(html, "table-danger").Count.ShouldBe(1);
    }

    [Fact]
    public async Task Confirmar_Completa_RegresaALaFactura()
    {
        _edicion.ConfirmAsync(DocumentId, UserId, Arg.Any<CancellationToken>()).Returns(ReferenciaStatusEnum.FACTURA_CONFIRMADA);

        var response = await PostAsync(DocumentoUrl, ConfirmarUrl, []);

        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe(DocumentoUrl + "#renglones");
        await _edicion.Received(1).ConfirmAsync(DocumentId, UserId, Arg.Any<CancellationToken>());
    }

    private static Dictionary<string, string> Campos(string cantidad = "10", string precio = "125.5", string unidad = "6") => new()
    {
        ["Edicion.Cantidad"] = cantidad,
        ["Edicion.PrecioUnitario"] = precio,
        ["Edicion.Unidad"] = unidad,
        ["Edicion.Descripcion"] = "Crema",
        ["Edicion.PaisOrigen"] = "",
        ["Edicion.Peso"] = "2.25",
        ["__Invariant"] = "Edicion.Cantidad"
    };

    private void GivenInvoice(InvoiceDetailDto invoice) =>
        _facturas.GetByDocumentAsync(DocumentId, Arg.Any<CancellationToken>())
            .Returns(new ReadInvoiceDto(new InvoiceDocumentDto(DocumentId, "factura.xml", 7, "R-000007"), invoice));

    private static InvoiceDetailDto Invoice() => new("F-1", new DateOnly(2026, 2, 12), "USD", "FOB", 1255m, "XML", null,
        [
            new InvoiceDetailLineDto(LineId, 1, "SIS-101", "Crema", 10m, "6", 125.50000m, 1255m, "FRA",
                LowConfidence: new Dictionary<string, decimal> { [InvoiceReadField.UnitPrice] = 62.5m })
        ],
        1255m, 0m, []);

    private static string Input(string html, string name) =>
        Regex.Match(html, $"<input[^>]*name=\"{Regex.Escape(name)}\"[^>]*>").Value;

    private async Task<string> HtmlAsync(string url, RolesEnum role = RolesEnum.CAPTURADOR)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Cookie", Session(role));
        return await ReadHtmlAsync(await Client().SendAsync(request, _ct));
    }

    private async Task<string> PostHtmlAsync(string getUrl, string postUrl, Dictionary<string, string> campos) =>
        await ReadHtmlAsync(await PostAsync(getUrl, postUrl, campos));

    // GET + POST: el POST lleva el token del formulario y la cookie de antiforgery de ese GET.
    private async Task<HttpResponseMessage> PostAsync(string getUrl, string postUrl, Dictionary<string, string> campos)
    {
        var client = Client();
        var session = Session(RolesEnum.CAPTURADOR);
        var get = new HttpRequestMessage(HttpMethod.Get, getUrl);
        get.Headers.Add("Cookie", session);
        var page = await client.SendAsync(get, _ct);
        var token = Regex.Match(await page.Content.ReadAsStringAsync(_ct),
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var antiforgery = page.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith(".AspNetCore.Antiforgery"));

        var post = new HttpRequestMessage(HttpMethod.Post, postUrl)
        {
            Content = new FormUrlEncodedContent(campos.Prepend(new("__RequestVerificationToken", token)))
        };
        post.Headers.Add("Cookie", $"{session}; {antiforgery}");
        return await client.SendAsync(post, _ct);
    }

    private async Task<string> ReadHtmlAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(_ct));
    }

    private string Session(RolesEnum role) => $"{AuthCookie.Name}={_factory.CreateToken(role, UserId).AccessToken}";

    private HttpClient Client() => _app.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost")
    });
}
