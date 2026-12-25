using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SIDAPA.application.DTOs.CaseFile.Documents;
using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.application.Interface.CaseFile.Documents;
using SIDAPA.application.Interface.CaseFile.Expediente;
using SIDAPA.application.Interface.Core;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.test.Views;

/// <summary>Plantilla vacía del layout de facturas (HU-08 / SCRUM-85): quién la puede bajar y qué trae.</summary>
public class PlantillaLayoutTests : IClassFixture<SidapaWebFactory>, IDisposable
{
    private const string SubirUrl = "/CargaFacturas/Subir/7";
    private const string NuevoAvisoUrl = "/Avisos/Nuevo";

    // Los encabezados que busca sidapa-reader (COLUMNS_BY_SHEET, app/readers/layout_reader.py). Con otro nombre, la columna
    // se lee vacía; si es la factura o el LN, se rechaza el archivo.
    private static readonly Dictionary<string, string> Encabezados = new()
    {
        ["Facturas"] = "NUMERO|PROVEEDOR|VALOR FACTURA|FLETES|SEGUROS|EMBALAJES|OTROS|INCOTERM|METODO VALORACION|MONEDA|PAIS FACTURACION|FECHA",
        ["Datos"] = "NUMERO FACTURA|LN|PARTE|FRACCION|DESC INGLES|DESC ESPANOL|PAIS|TLC|Unidad|CANTIDAD|PRECIO|PESO(KGS)|TOTAL",
        ["Identificadores"] = "NUMERO FACTURA|LN|CLAVE|IDENTIFICADOR|IDENTIFICADOR2|IDENTIFICADOR3",
        ["Permisos"] = "NUMERO FACTURA|LN|CLAVE|FIRMA|PERMISO|VALORDLLS|CANTIDAD",
        ["Series"] = "NUMERO FACTURA|LN|MARCA|MODELO|SUBMODELO|SERIE"
    };

    private readonly SidapaWebFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly IExpedienteReviewService _expedientes = Substitute.For<IExpedienteReviewService>();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public PlantillaLayoutTests(SidapaWebFactory factory)
    {
        _factory = factory;
        GivenReferencia(ReferenciaStatusEnum.EN_REVISION);
        var avisos = Substitute.For<IArrivalNoticeService>();
        avisos.GetCatalogsAsync(Arg.Any<OperationTypeEnum>(), Arg.Any<CancellationToken>()).Returns(new ArrivalNoticeCatalogsDto([], []));
        var notificaciones = Substitute.For<INotificationService>();
        notificaciones.GetRecentAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
        _app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IExpedienteReviewService>();
            s.AddSingleton(_expedientes);
            s.RemoveAll<IArrivalNoticeService>();
            s.AddSingleton(avisos);
            s.RemoveAll<INotificationService>();
            s.AddSingleton(notificaciones);
        }));
    }

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData(NuevoAvisoUrl, RolesEnum.CLIENTE)]
    [InlineData(SubirUrl, RolesEnum.CAPTURADOR)]
    public async Task Pantalla_OfreceLaPlantillaYLaLigaDescargaUnExcel(string url, RolesEnum role)
    {
        var client = ClientAs(role);

        var response = await client.GetAsync(await LigaAsync(client, url), _ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(DocumentFileRule.ContentTypeFor("plantilla.xlsx"));
    }

    [Fact]
    public async Task Subir_ReferenciaConFacturasConfirmadas_NoOfreceLaPlantilla()
    {
        GivenReferencia(ReferenciaStatusEnum.FACTURA_CONFIRMADA);

        (await ClientAs(RolesEnum.CAPTURADOR).GetStringAsync(SubirUrl, _ct)).ShouldNotContain("/plantillas/");
    }

    [Fact]
    public async Task Plantilla_TraeLasCincoHojasDelLayoutConSoloSusEncabezados()
    {
        var hojas = await HojasAsync();

        hojas.Select(hoja => hoja.Name).ShouldBe([.. Encabezados.Keys, "Descripcion"]);
        foreach (var (nombre, encabezados) in Encabezados)
            hojas.Single(hoja => hoja.Name == nombre).Rows
                .ShouldHaveSingleItem($"la hoja {nombre} debe ir vacía: una fila de ejemplo se cargaría como dato del cliente")
                .ShouldBe(encabezados.Split('|'));
    }

    [Fact]
    public async Task Plantilla_LaDescripcionExplicaCadaColumnaYLosValoresPorOmisionReales()
    {
        var descripcion = (await HojasAsync()).Single(hoja => hoja.Name == "Descripcion").Rows
            .SkipWhile(fila => fila[0] != "Hoja").Skip(1).ToList();

        descripcion.Select(fila => (fila[0], fila[1]))
            .ShouldBe(Encabezados.SelectMany(hoja => hoja.Value.Split('|').Select(columna => (hoja.Key, columna))));
        SiVaVacia("INCOTERM").ShouldBe($"Se toma {InvoiceLayoutRule.DefaultIncoterm}.");
        SiVaVacia("MONEDA").ShouldBe($"Se toma {InvoiceLayoutRule.DefaultCurrency}.");
        SiVaVacia("PAIS FACTURACION").ShouldBe($"Se toma {InvoiceLayoutRule.DefaultBillingCountry}.");

        string SiVaVacia(string columna) => descripcion.Single(fila => fila[0] == "Facturas" && fila[1] == columna)[4];
    }

    private void GivenReferencia(ReferenciaStatusEnum status) =>
        _expedientes.GetAsync(7, Arg.Any<CancellationToken>()).Returns(new ExpedienteReviewDto(
            new ExpedienteDetailDto(7, "R-000007", "Importadora Norte", "AICM", "Importación", status, status.ToString(),
                null, null, null, new DateTime(2026, 12, 25, 16, 0, 0), [], [], []),
            [], CanBeReviewed: true));

    private async Task<IReadOnlyList<SheetPreviewDto>> HojasAsync()
    {
        var client = ClientAs(RolesEnum.CLIENTE);
        using var contenido = new MemoryStream(await client.GetByteArrayAsync(await LigaAsync(client, NuevoAvisoUrl), _ct));
        using var scope = _app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ISpreadsheetPreviewReader>().Read(contenido).Sheets;
    }

    private async Task<string> LigaAsync(HttpClient client, string url)
    {
        var liga = Regex.Match(await client.GetStringAsync(url, _ct), "href=\"(/plantillas/[^\"]+\\.xlsx)\" download").Groups[1].Value;
        liga.ShouldNotBeEmpty($"{url} no ofrece la plantilla");
        return liga;
    }

    private HttpClient ClientAs(RolesEnum role)
    {
        var client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost")
        });
        client.DefaultRequestHeaders.Add("Cookie", $"{AuthCookie.Name}={_factory.CreateToken(role, userId: 21, clientId: 10).AccessToken}");
        return client;
    }
}
