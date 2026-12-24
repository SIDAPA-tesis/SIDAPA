using System.Globalization;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceLineRule"/>: límites de un renglón corregido y su importe (HU-07 / SCRUM-78).</summary>
public class InvoiceLineRuleTests
{
    [Theory]
    [InlineData("0.001", "0", null)]                                  // mínimos: cantidad de una milésima, precio cero
    [InlineData("99999999999.999", "1", "99999999999.999")]           // topes de cantidad y peso
    [InlineData("1", "99999999999.99999", "0.001")]                   // tope del precio, mínimo del peso
    public void EnsureValid_EnElLimiteExacto_LoAcepta(string quantity, string unitPrice, string? weight) =>
        Should.NotThrow(() => InvoiceLineRule.EnsureValid(Number(quantity), Number(unitPrice), new string('x', 300),
            weight is null ? null : Number(weight)));

    [Theory]
    [InlineData("0", "1", null, "La cantidad debe ser mayor a cero.")]
    [InlineData("-1", "1", null, "La cantidad debe ser mayor a cero.")]
    [InlineData("1.0001", "1", null, "La cantidad acepta hasta 3 decimales.")]
    [InlineData("100000000000", "1", null, "La cantidad es demasiado grande.")]
    [InlineData("1", "-0.01", null, "El precio unitario no puede ser negativo.")]
    [InlineData("1", "1.000001", null, "El precio unitario acepta hasta 5 decimales.")]
    [InlineData("1", "100000000000", null, "El precio unitario es demasiado grande.")]
    [InlineData("1", "1", "0", "El peso debe ser mayor a cero")]
    [InlineData("1", "1", "1.0001", "El peso acepta hasta 3 decimales.")]
    [InlineData("1", "1", "100000000000", "El peso es demasiado grande.")]
    [InlineData("99999999999", "99999", null, "El importe es demasiado grande")]
    public void EnsureValid_FueraDelLimite_DiceQueDatoCorregir(string quantity, string unitPrice, string? weight, string message) =>
        Should.Throw<InvalidInvoiceLineException>(() => InvoiceLineRule.EnsureValid(Number(quantity), Number(unitPrice), null,
            weight is null ? null : Number(weight))).Message.ShouldStartWith(message);

    [Fact]
    public void EnsureValid_DescripcionDe301Caracteres_LaRechaza() =>
        Should.Throw<InvalidInvoiceLineException>(() => InvoiceLineRule.EnsureValid(1m, 1m, new string('x', 301), null));

    [Theory]
    [InlineData("10", "125.5", "1255")]
    [InlineData("3", "0.33333", "1")]
    [InlineData("1", "0.125", "0.13")]   // medio centavo hacia arriba; el redondeo bancario daría 0.12
    public void AmountOf_RedondeaADosDecimales(string quantity, string unitPrice, string expected) =>
        InvoiceLineRule.AmountOf(Number(quantity), Number(unitPrice)).ShouldBe(Number(expected));

    [Theory]
    [InlineData("11", "125.5", "1255", 100, true)]      // cambió la cantidad
    [InlineData("10", "126", "1255", 100, true)]        // cambió el precio
    [InlineData("10", "125.5", null, 100, true)]        // no había importe
    [InlineData("10", "125.5", "1255", 84, true)]       // importe dudoso
    [InlineData("10", "125.5", "1255", 85, false)]      // en el umbral ya no es dudoso
    public void ShouldRecalculateAmount_SoloSiHaceFalta(string quantity, string unitPrice, string? amount, int confidence, bool expected)
    {
        var before = new InvoiceLineEntity
        {
            Quantity = 10m, UnitPrice = 125.5m, Amount = amount is null ? null : Number(amount),
            FieldConfidence = new Dictionary<string, decimal> { [InvoiceReadField.Amount] = confidence }
        };
        var after = new InvoiceLineEntity { Quantity = Number(quantity), UnitPrice = Number(unitPrice) };

        InvoiceLineRule.ShouldRecalculateAmount(before, after).ShouldBe(expected);
    }

    private static decimal Number(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
}
