using SIDAPA.infraestructure.TestInvoices;

namespace SIDAPA.infraestructure.test.TestInvoices;

/// <summary>El juego de prueba embebido cumple los números que pide SCRUM-75.</summary>
public class EmbeddedExpectedInvoiceProviderTests
{
    [Fact]
    public void GetAll_FacturasDeLaTarea_TienenLosRenglonesYTotalesPedidos()
    {
        var invoices = new EmbeddedExpectedInvoiceProvider().GetAll().ToDictionary(e => e.FileName, e => e.Invoice);

        var sisley = invoices["prueba-2602004783.xml"];
        (sisley.Lines.Count, sisley.Lines.Sum(line => line.Amount), sisley.ValueInCurrency)
            .ShouldBe((13, 166_320.40m, 166_320.40m));
        var different = invoices["prueba-2602004788.xml"];
        (different.Lines.Sum(line => line.Amount), different.ValueInCurrency).ShouldBe((3_184_137.51m, 3_184_147.51m));
    }

    [Fact]
    public void GetAll_CadaFacturaTieneSuXmlParaSubir()
    {
        foreach (var expected in new EmbeddedExpectedInvoiceProvider().GetAll())
            File.Exists(Path.Combine(AppContext.BaseDirectory, "TestInvoices", expected.FileName)).ShouldBeTrue(expected.FileName);
    }
}
