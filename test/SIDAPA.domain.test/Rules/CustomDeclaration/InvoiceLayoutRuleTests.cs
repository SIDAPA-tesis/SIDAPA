using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceLayoutRule"/>: qué archivo y qué referencia aceptan un layout (HU-08 / SCRUM-82).</summary>
public class InvoiceLayoutRuleTests
{
    [Theory]
    [InlineData("layout.xlsx")]
    [InlineData("layout.xls")]   // el layout de los anexos viene en este formato
    [InlineData("LAYOUT.XLSX")]
    public void EnsureIsExcel_Excel_LoAcepta(string fileName) =>
        Should.NotThrow(() => InvoiceLayoutRule.EnsureIsExcel(fileName));

    [Theory]
    [InlineData("layout.pdf")]
    [InlineData("layout.csv")]
    [InlineData("layout.xlsx.exe")]
    [InlineData("layout")]
    [InlineData("")]
    public void EnsureIsExcel_OtroArchivo_LoRechaza(string fileName) =>
        Should.Throw<InvoiceLayoutNotExcelException>(() => InvoiceLayoutRule.EnsureIsExcel(fileName));

    [Theory]
    [InlineData(ReferenciaStatusEnum.RECIBIDA)]
    [InlineData(ReferenciaStatusEnum.FACTURA_LEIDA)]   // la última etapa en que todavía se cargan
    public void EnsureCanLoad_AntesDeConfirmarFacturas_LoPermite(ReferenciaStatusEnum status) =>
        Should.NotThrow(() => InvoiceLayoutRule.EnsureCanLoad(status));

    [Theory]
    [InlineData(ReferenciaStatusEnum.FACTURA_CONFIRMADA)]
    [InlineData((ReferenciaStatusEnum)15)]
    public void EnsureCanLoad_FacturasYaConfirmadas_LoRechaza(ReferenciaStatusEnum status) =>
        Should.Throw<ReferenciaNotOpenToInvoicesException>(() => InvoiceLayoutRule.EnsureCanLoad(status));

    [Theory]
    [InlineData("3304999900", "33049999", "00")]
    [InlineData("33049999", "33049999", null)]
    [InlineData("330499990", null, null)]
    [InlineData("", null, null)]
    [InlineData(null, null, null)]
    public void SplitFraccion_SeparaLaFraccionDelNico(string? digits, string? fraccion, string? nico) =>
        InvoiceLayoutRule.SplitFraccion(digits).ShouldBe((fraccion, nico));
}
