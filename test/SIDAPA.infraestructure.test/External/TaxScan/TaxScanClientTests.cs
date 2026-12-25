using System.Net;
using System.Text;
using SIDAPA.application.DTOs.TaxScan;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.infraestructure.ApiClients;

namespace SIDAPA.infraestructure.test.External.TaxScan;

/// <summary>
/// Contrato con sidapa-reader (POST /invoices/read y /layouts/read, multipart, JSON snake_case) probado con un
/// <see cref="HttpMessageHandler"/> falso: sin red ni lector real. Reemplaza a DevTaxScanController.
/// </summary>
public class TaxScanClientTests
{
    private const string ReaderJson = """
        {
          "read_source": "XML",
          "invoice_number": "F-1001",
          "invoice_date": "2026-11-20",
          "currency": "USD",
          "incoterm": "FOB",
          "supplier": { "name": "ACME Corp", "tax_id": "US123", "address": "Main St 1", "country": "USA" },
          "total": 1500.50,
          "lines": [
            { "part_number": "P-1", "description": "Tornillo", "quantity": 100, "unit": "PZA",
              "unit_price": 15.005, "amount": 1500.50, "origin_country": "CHN", "confidence": 0.97,
              "field_confidence": { "unit_price": 62.5, "origin_country": 100 } }
          ],
          "warnings": ["no se encontró el incoterm en la línea 2"],
          "field_confidence": { "incoterm": 70, "supplier.tax_id": 99.5 }
        }
        """;

    private const string LayoutJson = """
        {
          "invoices": [
            { "row": 2, "invoice_number": "F-1", "invoice_date": "2026-02-10", "supplier_name": "ACME", "total": 100.5,
              "freight": 10, "insurance": null, "packaging": null, "other_incrementables": 2.5, "incoterm": null,
              "valuation_method": "1", "currency": "MXP", "billing_country": "FRA",
              "lines": [
                { "line_number": 10, "part_number": "P-1", "fraccion": "3304999900", "description": "Cream",
                  "description_es": "Crema", "origin_country": "FRA", "applies_trade_agreement": true, "unit": "6",
                  "quantity": 1, "unit_price": 100.5, "weight_kg": null, "amount": 100.5,
                  "identificadores": [{ "clave": "TL", "complement1": "EMU", "complement2": null, "complement3": null }],
                  "permits": [{ "clave": "C1", "signature": "ABC", "permit_number": "123", "value_usd": 5.5, "quantity": 2 }],
                  "series": [{ "brand": "HP", "model": "X", "submodel": null, "serial_number": "SN-1" }] }
              ],
              "blank_fields": ["incoterm"], "warnings": ["aviso"] }
          ],
          "skipped_rows": [
            { "sheet": "Datos", "row": 7, "invoice_number": "F-1", "line_number": null, "reason": "Falta el número de renglón (LN)." }
          ],
          "warnings": []
        }
        """;

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private static (TaxScanClient Client, StubHandler Handler) Create(HttpStatusCode status = HttpStatusCode.OK, string body = ReaderJson)
    {
        var handler = new StubHandler(status, body);
        return (new TaxScanClient(new HttpClient(handler) { BaseAddress = new Uri("http://reader.test/") }), handler);
    }

    private static MemoryStream File() => new(Encoding.ASCII.GetBytes("%PDF-1.4 factura"));

    [Fact]
    public async Task ReadInvoiceAsync_MapeaElJsonSnakeCaseAlDto()
    {
        var (client, _) = Create();

        var result = await client.ReadInvoiceAsync(File(), "factura.pdf", _ct);

        result.ReadSource.ShouldBe("XML");
        result.InvoiceNumber.ShouldBe("F-1001");
        result.InvoiceDate.ShouldBe(new DateOnly(2026, 11, 20));
        result.Currency.ShouldBe("USD");
        result.Supplier.ShouldNotBeNull().TaxId.ShouldBe("US123");
        result.Total.ShouldBe(1500.50m);
        var line = result.Lines.ShouldHaveSingleItem();
        line.PartNumber.ShouldBe("P-1");
        line.UnitPrice.ShouldBe(15.005m);
        line.OriginCountry.ShouldBe("CHN");
        result.Warnings.ShouldHaveSingleItem().ShouldContain("incoterm");
    }

    [Fact]
    public async Task ReadInvoiceAsync_SeguridadPorDato_ConservaLasClavesDelLector()
    {
        var (client, _) = Create();

        var result = await client.ReadInvoiceAsync(File(), "factura.pdf", _ct);

        result.FieldConfidence.ShouldBe(new Dictionary<string, decimal> { ["incoterm"] = 70m, ["supplier.tax_id"] = 99.5m });
        result.Lines.Single().FieldConfidence.ShouldBe(new Dictionary<string, decimal> { ["unit_price"] = 62.5m, ["origin_country"] = 100m });
    }

    [Fact]
    public async Task ReadInvoiceAsync_LectorSinSeguridadPorDato_QuedaNull()
    {
        var (client, _) = Create(body: ReaderJson.Replace("\"field_confidence\"", "\"otro\""));

        var result = await client.ReadInvoiceAsync(File(), "factura.pdf", _ct);

        result.FieldConfidence.ShouldBeNull();
        result.Lines.Single().FieldConfidence.ShouldBeNull();
    }

    [Fact]
    public async Task ReadInvoiceAsync_PosteaMultipartAInvoicesRead()
    {
        var (client, handler) = Create();

        await client.ReadInvoiceAsync(File(), "factura.pdf", _ct);

        handler.Request.ShouldNotBeNull();
        handler.Request.Method.ShouldBe(HttpMethod.Post);
        handler.Request.RequestUri!.AbsoluteUri.ShouldBe("http://reader.test/invoices/read");
        handler.ContentType.ShouldStartWith("multipart/form-data");
        handler.Body.ShouldContain("name=file");
        handler.Body.ShouldContain("filename=factura.pdf");
    }

    [Theory]
    [InlineData("factura.pdf", "application/pdf")]
    [InlineData("cfdi.XML", "application/xml")]
    [InlineData("lista.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("lista.xls", "application/vnd.ms-excel")]
    [InlineData("foto.jpg", "application/octet-stream")]
    public async Task ReadInvoiceAsync_MandaElContentTypeSegunLaExtension(string fileName, string expected)
    {
        var (client, handler) = Create();

        await client.ReadInvoiceAsync(File(), fileName, _ct);

        handler.Body.ShouldContain($"Content-Type: {expected}");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ReadInvoiceAsync_ErrorDelLector_LanzaConCodigoYArchivo(HttpStatusCode status)
    {
        var (client, _) = Create(status, """{"detail":"archivo ilegible"}""");

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => client.ReadInvoiceAsync(File(), "factura.pdf", _ct));

        ex.Message.ShouldContain(((int)status).ToString());
        ex.Message.ShouldContain("factura.pdf");
        ex.Message.ShouldContain("archivo ilegible");
    }

    [Fact]
    public async Task ReadInvoiceAsync_RespuestaNull_Lanza()
    {
        var (client, _) = Create(body: "null");

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => client.ReadInvoiceAsync(File(), "factura.pdf", _ct));

        ex.Message.ShouldContain("empty response");
    }

    [Fact]
    public async Task ReadLayoutAsync_MapeaFacturasRenglonesYFilasNoCargadas()
    {
        var (client, handler) = Create(body: LayoutJson);

        var result = await client.ReadLayoutAsync(File(), "layout.xls", _ct);

        handler.Request.ShouldNotBeNull().RequestUri!.AbsoluteUri.ShouldBe("http://reader.test/layouts/read");
        var invoice = result.Invoices.ShouldHaveSingleItem();
        (invoice.Row, invoice.InvoiceNumber, invoice.InvoiceDate).ShouldBe((2, "F-1", new DateOnly(2026, 2, 10)));
        (invoice.Freight, invoice.OtherIncrementables, invoice.ValuationMethod, invoice.BillingCountry).ShouldBe((10m, 2.5m, "1", "FRA"));
        invoice.BlankFields.ShouldBe([LayoutField.Incoterm]);
        var line = invoice.Lines.ShouldHaveSingleItem();
        (line.LineNumber, line.Fraccion, line.DescriptionEs, line.AppliesTradeAgreement).ShouldBe((10, "3304999900", "Crema", true));
        line.Identificadores.ShouldBe([new LayoutIdentificadorDto("TL", "EMU", null, null)]);
        line.Permits.ShouldBe([new LayoutPermitDto("C1", "ABC", "123", 5.5m, 2m)]);
        line.Series.ShouldBe([new LayoutSeriesDto("HP", "X", null, "SN-1")]);
        result.SkippedRows.ShouldBe([new LayoutSkippedRowDto("Datos", 7, "F-1", null, "Falta el número de renglón (LN).")]);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task ReadLayoutAsync_ArchivoQueNoSePuedeLeer_LanzaConElMotivoDelLector(HttpStatusCode status)
    {
        var (client, _) = Create(status, """{"detail":"El archivo no trae la hoja Datos."}""");

        (await Should.ThrowAsync<InvoiceLayoutUnreadableException>(() => client.ReadLayoutAsync(File(), "layout.xlsx", _ct)))
            .Message.ShouldBe("El archivo no trae la hoja Datos.");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]   // un lector anterior a SCRUM-82 no tiene /layouts/read
    public async Task ReadLayoutAsync_FallaDelLector_LanzaQueNoEstaDisponible(HttpStatusCode status)
    {
        var (client, _) = Create(status, "Internal Server Error");

        await Should.ThrowAsync<InvoiceReaderUnavailableException>(() => client.ReadLayoutAsync(File(), "layout.xlsx", _ct));
    }

    [Fact]
    public async Task ReadLayoutAsync_LectorApagado_LanzaQueNoEstaDisponible()
    {
        var client = Failing(new HttpRequestException("Connection refused"));

        await Should.ThrowAsync<InvoiceReaderUnavailableException>(() => client.ReadLayoutAsync(File(), "layout.xlsx", _ct));
    }

    [Fact]
    public async Task ReadLayoutAsync_SeAgotaElTiempo_LanzaQueNoEstaDisponible()
    {
        var client = Failing(new TaskCanceledException());

        await Should.ThrowAsync<InvoiceReaderUnavailableException>(() => client.ReadLayoutAsync(File(), "layout.xlsx", _ct));
    }

    [Fact]
    public async Task ReadLayoutAsync_ElUsuarioCancela_NoCulpaAlLector()
    {
        var client = Failing(new TaskCanceledException());

        await Should.ThrowAsync<OperationCanceledException>(() =>
            client.ReadLayoutAsync(File(), "layout.xlsx", new CancellationToken(canceled: true)));
    }

    private static TaxScanClient Failing(Exception error) =>
        new(new HttpClient(new FailingHandler(error)) { BaseAddress = new Uri("http://reader.test/") });

    private sealed class FailingHandler(Exception error) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromException<HttpResponseMessage>(error);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = "";
        public string ContentType { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            if (request.Content is not null)
            {
                ContentType = request.Content.Headers.ContentType?.ToString() ?? "";
                Body = await request.Content.ReadAsStringAsync(ct);
            }
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
