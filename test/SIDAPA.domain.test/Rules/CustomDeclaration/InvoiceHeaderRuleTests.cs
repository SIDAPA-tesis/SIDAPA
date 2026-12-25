using System.Globalization;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceHeaderRule"/>: límites de los datos generales corregidos (HU-07 / SCRUM-80).</summary>
public class InvoiceHeaderRuleTests
{
    [Theory]
    [InlineData(40, "99999999999999.99")]   // topes de las columnas
    [InlineData(1, "0")]                    // un CFDI de traslado trae total 0
    [InlineData(1, null)]
    public void EnsureValid_EnElLimiteExacto_LoAcepta(int numberLength, string? total) =>
        Should.NotThrow(() => InvoiceHeaderRule.EnsureValid(new string('F', numberLength), Number(total)));

    [Fact]
    public void EnsureValid_TodoVacio_LoAcepta() => Should.NotThrow(() => InvoiceHeaderRule.EnsureValid(null, null));

    [Theory]
    [InlineData(41, "1", "El número de factura acepta hasta 40 caracteres.")]
    [InlineData(1, "-0.01", "El total no puede ser negativo.")]
    [InlineData(1, "100000000000000", "El total es demasiado grande.")]
    [InlineData(1, "1.001", "El total acepta hasta 2 decimales.")]
    public void EnsureValid_FueraDelLimite_DiceQueDatoCorregir(int numberLength, string total, string message) =>
        Should.Throw<InvalidInvoiceHeaderException>(() => InvoiceHeaderRule.EnsureValid(new string('F', numberLength), Number(total)))
            .Message.ShouldBe(message);

    private static decimal? Number(string? value) => value is null ? null : decimal.Parse(value, CultureInfo.InvariantCulture);
}
