using System.Diagnostics;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.DTOs.External.CloudStorage;
using SIDAPA.application.Interface.External.CloudStorage;
using SIDAPA.application.Services.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.infraestructure.ApiClients;
using SIDAPA.infraestructure.Repositories.CustomDeclaration.Invoices;
using SIDAPA.infraestructure.TestInvoices;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.TestInvoices;

/// <summary>
/// SCRUM-75 de punta a punta: XML de prueba → sidapa-reader REAL → PostgreSQL → % de campos leídos bien. Solo el bucket
/// es un doble. Se omite sin <c>SIDAPA_READER_URL</c> (p. ej. http://localhost:8000).
/// </summary>
[Collection(PostgresCollection.Name)]
public class InvoiceReadingAccuracyTests(PostgresFixture db, ITestOutputHelper output)
{
    private static readonly TimeSpan MaxReadingTime = TimeSpan.FromMinutes(1);
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("prueba-2602004783.xml", null)]
    [InlineData("prueba-2602004788.xml",
        "Los renglones suman 3,184,137.51 y el total de la factura es 3,184,147.51: diferencia de 10.00.")]
    [InlineData("prueba-2602009001.xml", null)]
    public async Task ReadAsync_CfdiDePrueba_SeLeeCompletoEnMenosDeUnMinuto(string fileName, string? differenceWarning)
    {
        var readerUrl = Environment.GetEnvironmentVariable("SIDAPA_READER_URL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(readerUrl), "Define SIDAPA_READER_URL para medir con el lector real.");
        var document = await UploadedDocumentAsync(fileName);
        await using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "TestInvoices", fileName));
        var bucket = Substitute.For<ICloudStorageService>();
        bucket.DownloadAsync(document.BucketPath, Arg.Any<CancellationToken>())
            .Returns(new CloudStorageDownloadResult(file, "application/xml", file.Length));
        using var http = new HttpClient { BaseAddress = new Uri(readerUrl!.TrimEnd('/') + "/") };

        var watch = Stopwatch.StartNew();
        await using (var context = db.CreateContext())
            await new InvoiceReadingService(new InvoiceRepository(context), new TaxScanClient(http), bucket).ReadAsync(document, _ct);
        watch.Stop();

        await using var verify = db.CreateContext();
        var queries = new InvoiceQueryService(new InvoiceRepository(verify), new EmbeddedExpectedInvoiceProvider());
        var accuracy = (await queries.GetAccuracyAsync(_ct)).Single(item => item.FileName == fileName).Accuracy.ShouldNotBeNull();
        var invoice = (await queries.GetByDocumentAsync(document.DocumentId, _ct))!.Invoice.ShouldNotBeNull();
        Report(fileName, accuracy, invoice, watch.Elapsed);

        accuracy.Mismatches.ShouldBeEmpty();
        watch.Elapsed.ShouldBeLessThan(MaxReadingTime);
        invoice.Warnings.Where(warning => warning.Contains("diferencia"))
            .ShouldBe(differenceWarning is null ? [] : [differenceWarning]);
    }

    private async Task<UnreadInvoiceDocumentDto> UploadedDocumentAsync(string fileName)
    {
        await using var context = db.CreateContext();
        var client = await TestData.ClientAsync(context);
        var uploader = await TestData.UserAsync(context);
        var referencia = await TestData.ReferenciaAsync(context, client.Id);
        var document = await TestData.DocumentAsync(context, referencia.Id, uploader.Id);
        document.FileName = fileName;
        await context.SaveChangesAsync(_ct);
        return new UnreadInvoiceDocumentDto(document.Id, referencia.Id, fileName, document.BucketPath);
    }

    private void Report(string fileName, InvoiceAccuracy accuracy, InvoiceDetailDto invoice, TimeSpan elapsed)
    {
        output.WriteLine($"{fileName}: {accuracy.CorrectFields} de {accuracy.EvaluatedFields} campos, " +
                         $"{InvoiceAccuracyRule.Percentage(accuracy.CorrectFields, accuracy.EvaluatedFields)} %, " +
                         $"{invoice.Lines.Count} renglones, {elapsed.TotalMilliseconds:0} ms");
        foreach (var mismatch in accuracy.Mismatches)
            output.WriteLine($"  mal: {mismatch}");
        foreach (var warning in invoice.Warnings)
            output.WriteLine($"  aviso: {warning}");
    }
}
