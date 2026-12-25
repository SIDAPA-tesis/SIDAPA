using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute.ExceptionExtensions;
using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CaseFile.Expediente;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.presentation.Controllers.Web.CustomDeclaration.Invoices;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.test.Controllers.CustomDeclaration.Invoices;

/// <summary>
/// Pruebas de <see cref="CargaFacturasController"/>: quién sube el layout y cómo se reporta lo que no se cargó
/// (HU-08 / SCRUM-83). Qué filas se rechazan se prueba en application y en sidapa-reader.
/// </summary>
public class CargaFacturasControllerTests : IClassFixture<SidapaWebFactory>, IDisposable
{
    private const int ReferenciaId = 7;
    private const int DocumentId = 31;
    private const int UserId = 4;
    private const string SubirUrl = "/CargaFacturas/Subir/7";
    private const string ResultadoUrl = "/CargaFacturas/Resultado/31";
    private const string SinNumeroDeFactura = "El renglón no trae número de factura.";
    private const string SinLn = "El renglón no trae número de renglón (LN).";

    private readonly SidapaWebFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly IInvoiceLayoutService _layouts = Substitute.For<IInvoiceLayoutService>();
    private readonly IExpedienteReviewService _expedientes = Substitute.For<IExpedienteReviewService>();
    private readonly INotificationService _notificaciones = Substitute.For<INotificationService>();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public CargaFacturasControllerTests(SidapaWebFactory factory)
    {
        _factory = factory;
        _notificaciones.GetRecentAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        GivenReferencia(ReferenciaStatusEnum.EN_REVISION);
        _app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IInvoiceLayoutService>();
            s.AddSingleton(_layouts);
            s.RemoveAll<IExpedienteReviewService>();
            s.AddSingleton(_expedientes);
            s.RemoveAll<INotificationService>();
            s.AddSingleton(_notificaciones);
        }));
    }

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData("GET", SubirUrl, RolesEnum.GLOSADOR)]   // el Glosador consulta, no captura
    [InlineData("GET", SubirUrl, RolesEnum.CLIENTE)]
    [InlineData("POST", SubirUrl, RolesEnum.GLOSADOR)]
    [InlineData("POST", SubirUrl, RolesEnum.CLIENTE)]
    [InlineData("GET", ResultadoUrl, RolesEnum.CLIENTE)]
    public async Task Pantallas_RolSinPermiso_RedirigeAAccesoDenegado(string method, string url, RolesEnum role)
    {
        var response = await SendAsync(new HttpRequestMessage(new HttpMethod(method), url), role);

        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe("/Auth/Denied");
        _layouts.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(SubirUrl)]
    [InlineData(ResultadoUrl)]
    public async Task Pantallas_SinSesion_MandaAlLogin(string url)
    {
        var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), role: null);

        response.Headers.Location.ShouldNotBeNull().ToString().ShouldContain("/Auth/Login");
    }

    [Fact]
    public async Task Subir_Capturador_VeLaReferenciaYElFormularioParaLosDosFormatos()
    {
        var html = await HtmlAsync(SubirUrl);

        html.ShouldContain("R-000007");
        html.ShouldContain("Importadora Norte");
        html.ShouldContain("accept=\".xlsx,.xls\"");
        html.ShouldContain("enctype=\"multipart/form-data\"");
        html.ShouldNotContain("alert-danger");   // sin errores, el resumen de validación pintaría un recuadro rojo vacío
    }

    [Fact]
    public async Task Subir_ReferenciaConFacturasConfirmadas_LoExplicaSinFormulario()
    {
        GivenReferencia(ReferenciaStatusEnum.FACTURA_CONFIRMADA);

        var html = await HtmlAsync(SubirUrl);

        html.ShouldContain("ya están confirmadas");
        html.ShouldNotContain("type=\"file\"");
    }

    [Fact]
    public async Task Subir_ReferenciaInexistente_Regresa404()
    {
        var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, "/CargaFacturas/Subir/999"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SubirPost_LayoutValido_LoCargaALaReferenciaYMandaAlResultado()
    {
        LoadInvoiceLayoutDto? cargado = null;
        _layouts.LoadAsync(Arg.Do<LoadInvoiceLayoutDto>(upload => cargado = upload), Arg.Any<CancellationToken>()).Returns(Load());

        var response = await PostAsync("layout.xls", [1, 2, 3]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldBe(ResultadoUrl);
        var upload = cargado.ShouldNotBeNull();
        (upload.ReferenciaId, upload.FileName, upload.SizeInBytes, upload.UserId).ShouldBe((ReferenciaId, "layout.xls", 3L, UserId));
    }

    [Fact]
    public async Task SubirPost_SinArchivo_LoPideSinCargarNada()
    {
        var html = await ReadHtmlAsync(await PostAsync(fileName: null, []));

        html.ShouldContain("Elige el archivo de Excel con el layout de facturas.");
        html.ShouldContain("R-000007");
        await _layouts.DidNotReceiveWithAnyArgs().LoadAsync(default!, default);
    }

    [Fact]
    public async Task SubirPost_ElServicioLoRechaza_MuestraElMotivoYElFormularioDeNuevo()
    {
        _layouts.LoadAsync(Arg.Any<LoadInvoiceLayoutDto>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvoiceLayoutUnreadableException("Al archivo le falta la hoja Datos."));

        var html = await ReadHtmlAsync(await PostAsync("layout.xlsx", [1]));

        html.ShouldContain("Al archivo le falta la hoja Datos.");
        html.ShouldContain("R-000007");
        html.ShouldContain("type=\"file\"");
    }

    [Fact]
    public async Task SubirPost_SinAntiforgery_SeRechazaSinCargarNada()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent([1]), "Archivo", "layout.xls" } };

        var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, SubirUrl) { Content = form });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _layouts.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Resultado_RenglonesSinFacturaOSinLn_LosListaConSuFilaYSuMotivo()
    {
        GivenLoad(Load(
            new SkippedLayoutRowDto("Datos", 15, null, "3", SinNumeroDeFactura),
            new SkippedLayoutRowDto("Datos", 48, "F-1", null, SinLn)));

        var html = await HtmlAsync(ResultadoUrl);

        html.ShouldContain("2 filas no se cargaron");
        var filas = Rows(html);
        filas.ShouldContain($"Datos|15|—|3|{SinNumeroDeFactura}");
        filas.ShouldContain($"Datos|48|F-1|—|{SinLn}");
    }

    [Fact]
    public async Task Resultado_TodoCargado_ResumeYLoDice()
    {
        GivenLoad(Load());

        var html = await HtmlAsync(ResultadoUrl);

        html.ShouldContain("Se cargaron 2 facturas con 12 renglones.");
        html.ShouldContain("Todas las filas del archivo se cargaron.");
        html.ShouldNotContain("no se cargaron");
    }

    [Fact]
    public async Task Resultado_ConIdentificadoresPermisosYSeries_DiceCuantosSeUnieronYEnQueFactura()
    {
        var load = Load();
        GivenLoad(load with { Invoices = [load.Invoices[0], load.Invoices[1] with { IdentificadorCount = 2, SeriesCount = 1 }] });

        var html = await HtmlAsync(ResultadoUrl);

        html.ShouldContain("Se unieron 2 identificadores y 1 serie a su renglón.");
        Regex.Matches(html, ">2 identificadores y 1 serie</span>").Count.ShouldBe(1);   // solo en la factura que los trae
    }

    [Fact]
    public async Task Resultado_CadaFactura_LigaASuPropiaRevision()
    {
        GivenLoad(Load());

        var html = await HtmlAsync(ResultadoUrl);

        html.ShouldContain("href=\"/Facturas/Documento/31?facturaId=90\"");
        html.ShouldContain("href=\"/Facturas/Documento/31?facturaId=91\"");
    }

    [Fact]
    public async Task Resultado_Glosador_LoConsulta()
    {
        GivenLoad(Load());

        (await HtmlAsync(ResultadoUrl, RolesEnum.GLOSADOR)).ShouldContain("Resultado de la carga");
    }

    [Fact]
    public async Task Resultado_DocumentoQueNoEsLayout_Regresa404()
    {
        _layouts.GetByDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns((InvoiceLayoutLoadDto?)null);

        var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, ResultadoUrl));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private void GivenReferencia(ReferenciaStatusEnum status) =>
        _expedientes.GetAsync(ReferenciaId, Arg.Any<CancellationToken>()).Returns(new ExpedienteReviewDto(
            new ExpedienteDetailDto(ReferenciaId, "R-000007", "Importadora Norte", "AICM", "Importación", status, status.ToString(),
                null, null, null, new DateTime(2026, 12, 25, 16, 0, 0), [], [], []),
            [], CanBeReviewed: true));

    private void GivenLoad(InvoiceLayoutLoadDto load) =>
        _layouts.GetByDocumentAsync(DocumentId, Arg.Any<CancellationToken>()).Returns(load);

    private static InvoiceLayoutLoadDto Load(params SkippedLayoutRowDto[] skipped) => new(
        new InvoiceDocumentDto(DocumentId, "layout.xls", ReferenciaId, "R-000007"),
        [
            new LoadedInvoiceDto(90, "F-1", 10, "USD", 100m, 100m, [], IsConfirmed: false),
            new LoadedInvoiceDto(91, "F-2", 2, "USD", 50m, 50m, [], IsConfirmed: false)
        ],
        skipped);

    /// <summary>Cada fila de las tablas como "celda|celda|…".</summary>
    private static List<string> Rows(string html) => Regex.Matches(html, "<tr>(.*?)</tr>", RegexOptions.Singleline)
        .Select(row => string.Join('|', Regex.Matches(row.Groups[1].Value, "<t[dh][^>]*>(.*?)</t[dh]>", RegexOptions.Singleline)
            .Select(cell => cell.Groups[1].Value.Trim())))
        .ToList();

    private async Task<string> HtmlAsync(string url, RolesEnum role = RolesEnum.CAPTURADOR) =>
        await ReadHtmlAsync(await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), role));

    private async Task<string> ReadHtmlAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(_ct));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, RolesEnum? role = RolesEnum.CAPTURADOR,
        string? antiforgeryCookie = null)
    {
        var cookies = new List<string>();
        if (role is { } r)
            cookies.Add($"{AuthCookie.Name}={_factory.CreateToken(r, UserId).AccessToken}");
        if (antiforgeryCookie is not null)
            cookies.Add(antiforgeryCookie);
        if (cookies.Count > 0)
            request.Headers.Add("Cookie", string.Join("; ", cookies));

        var client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false, HandleCookies = false, BaseAddress = new Uri("https://localhost")
        });
        return await client.SendAsync(request, _ct);
    }

    // GET + POST: el POST lleva el token del formulario y la cookie de antiforgery de ese GET.
    private async Task<HttpResponseMessage> PostAsync(string? fileName, byte[] content)
    {
        var page = await SendAsync(new HttpRequestMessage(HttpMethod.Get, SubirUrl));
        var token = Regex.Match(await page.Content.ReadAsStringAsync(_ct),
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var cookie = page.Headers.GetValues("Set-Cookie").First(c => c.Contains("Antiforgery")).Split(';')[0];

        var form = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        if (fileName is not null)
            form.Add(new ByteArrayContent(content), "Archivo", fileName);
        return await SendAsync(new HttpRequestMessage(HttpMethod.Post, SubirUrl) { Content = form }, antiforgeryCookie: cookie);
    }
}
