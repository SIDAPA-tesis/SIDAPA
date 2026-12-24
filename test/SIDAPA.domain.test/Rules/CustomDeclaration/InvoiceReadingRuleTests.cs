using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceReadingRule"/> (HU-06 / SCRUM-73).</summary>
public class InvoiceReadingRuleTests
{
    [Theory]
    [InlineData("factura.xml", true)]
    [InlineData("FACTURA.XML", true)]
    [InlineData("factura.pdf", false)]   // el lector aún regresa datos de ejemplo para PDF
    [InlineData("factura.xlsx", false)]
    [InlineData("factura", false)]
    public void IsReadable_SoloLosFormatosQueElLectorYaLee(string fileName, bool expected) =>
        InvoiceReadingRule.IsReadable(fileName).ShouldBe(expected);

    [Theory]
    [InlineData("06", "6")]
    [InlineData("6", "6")]
    [InlineData("10", "10")]
    [InlineData(" 01 ", "1")]
    [InlineData("00", "0")]
    public void NormalizeUnitCode_QuitaLosCerosALaIzquierdaComoElApendice7(string code, string expected) =>
        InvoiceReadingRule.NormalizeUnitCode(code).ShouldBe(expected);
}
