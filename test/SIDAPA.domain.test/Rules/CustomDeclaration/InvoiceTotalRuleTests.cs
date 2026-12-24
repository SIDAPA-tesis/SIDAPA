using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceTotalRule"/> (HU-06 / SCRUM-75).</summary>
public class InvoiceTotalRuleTests
{
    [Fact]
    public void Warning_Factura2602004788_AvisaLaDiferenciaDeDiez() =>
        InvoiceTotalRule.Warning(3_184_147.51m, [3_000_000.00m, 184_137.51m])
            .ShouldBe("Los renglones suman 3,184,137.51 y el total de la factura es 3,184,147.51: diferencia de 10.00.");

    [Fact]
    public void Warning_LaSumaCoincide_NoAvisa() =>
        InvoiceTotalRule.Warning(166_320.40m, [144_000.00m, 22_320.4m]).ShouldBeNull();

    [Fact]
    public void Warning_UnCentavoDeMasEnLosRenglones_TambienAvisa() =>
        InvoiceTotalRule.Warning(100.00m, [100.01m])
            .ShouldBe("Los renglones suman 100.01 y el total de la factura es 100.00: diferencia de 0.01.");

    [Fact]
    public void Warning_SinRenglones_AvisaPorElTotalCompleto() =>
        InvoiceTotalRule.Warning(100.00m, []).ShouldNotBeNull().ShouldContain("diferencia de 100.00");

    [Fact]
    public void Warning_FaltaElTotalOUnImporte_NoCompara()
    {
        InvoiceTotalRule.Warning(null, [100.00m]).ShouldBeNull();
        InvoiceTotalRule.Warning(100.00m, [50.00m, null]).ShouldBeNull();
    }
}
