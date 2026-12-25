using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceReadWarningRule"/>: qué avisos se quitan al completar un dato (HU-07 / SCRUM-80).</summary>
public class InvoiceReadWarningRuleTests
{
    [Theory]
    [InlineData("incoterm", "No se encontró el incoterm.")]
    [InlineData("valor_moneda", "No se encontró el total de la factura.")]
    [InlineData("fecha_factura", "No se encontró la fecha de la factura.")]
    [InlineData("clave_moneda", "No se guardó la moneda «MXN»: no está vigente en el catálogo de monedas (Apéndice 5).")]
    [InlineData("numero_factura", "Se recortó el número de factura a 40 caracteres.")]
    [InlineData("incoterm", "El layout no trae el incoterm: se tomó DAP, su valor por omisión.")]
    public void WithoutResolved_DatoCompletado_QuitaSuAviso(string field, string warning) =>
        InvoiceReadWarningRule.WithoutResolved([warning], [new FieldChange(field, null, "nuevo")]).ShouldBeEmpty();

    [Fact]
    public void WithoutResolved_AvisosDeOtrosDatos_LosConserva()
    {
        string[] others =
        [
            "No se encontró el proveedor.",
            "No se encontró la moneda.",
            "No se encontró el incoterm en los renglones 1, 2."
        ];

        InvoiceReadWarningRule.WithoutResolved(others, [new FieldChange("incoterm", null, "FOB")]).ShouldBe(others);
    }

    [Fact]
    public void WithoutResolved_ElDatoSeVacia_ConservaElAviso() =>
        InvoiceReadWarningRule.WithoutResolved(["Se recortó el número de factura a 40 caracteres."],
            [new FieldChange("numero_factura", "F-1", null)]).ShouldHaveSingleItem();
}
