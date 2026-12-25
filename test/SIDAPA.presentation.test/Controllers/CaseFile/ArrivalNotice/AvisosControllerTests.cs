using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.application.Interface.Core;
using SIDAPA.domain.Enums.Core;
using SIDAPA.presentation.Controllers.Web.CaseFile.ArrivalNotice;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.test.Controllers.CaseFile.ArrivalNotice;

/// <summary><see cref="AvisosController"/> (HU-02): los errores del aviso de arribo se ven solo cuando los hay.</summary>
public class AvisosControllerTests : IClassFixture<SidapaWebFactory>, IDisposable
{
    private const string NuevoUrl = "/Avisos/Nuevo";

    private readonly SidapaWebFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly IArrivalNoticeService _avisos = Substitute.For<IArrivalNoticeService>();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public AvisosControllerTests(SidapaWebFactory factory)
    {
        _factory = factory;
        _avisos.GetCatalogsAsync(Arg.Any<OperationTypeEnum>(), Arg.Any<CancellationToken>())
            .Returns(new ArrivalNoticeCatalogsDto([], []));
        _app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IArrivalNoticeService>();
            s.AddSingleton(_avisos);
        }));
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Nuevo_AlAbrirlo_NoPintaElRecuadroDeError()
    {
        var html = await HtmlAsync(await SendAsync(new HttpRequestMessage(HttpMethod.Get, NuevoUrl)));

        html.ShouldContain("Enviar aviso de arribo");
        html.ShouldNotContain("alert-danger");
    }

    [Fact]
    public async Task NuevoPost_SinDatos_MuestraQueFaltaSinCrearElAviso()
    {
        // El POST lleva el token del formulario y la cookie de antiforgery de este GET.
        var page = await SendAsync(new HttpRequestMessage(HttpMethod.Get, NuevoUrl));
        var token = Regex.Match(await page.Content.ReadAsStringAsync(_ct),
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var cookie = page.Headers.GetValues("Set-Cookie").First(c => c.Contains("Antiforgery")).Split(';')[0];
        var post = new HttpRequestMessage(HttpMethod.Post, NuevoUrl)
        {
            Content = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } }
        };

        var html = await HtmlAsync(await SendAsync(post, cookie));

        html.ShouldContain("alert-danger");
        html.ShouldContain("Indica la fecha estimada de arribo.");
        await _avisos.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }

    private async Task<string> HtmlAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(_ct));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string? antiforgeryCookie = null)
    {
        var session = $"{AuthCookie.Name}={_factory.CreateToken(RolesEnum.CLIENTE, userId: 21, clientId: 10).AccessToken}";
        request.Headers.Add("Cookie", antiforgeryCookie is null ? session : $"{session}; {antiforgeryCookie}");
        var client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false, HandleCookies = false, BaseAddress = new Uri("https://localhost")
        });
        return await client.SendAsync(request, _ct);
    }
}
