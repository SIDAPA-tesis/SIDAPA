using System.Globalization;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceAccuracyRule"/> (SCRUM-75).</summary>
public class InvoiceAccuracyRuleTests
{
    // 5 generales + 4 del proveedor + 6 por cada uno de los 2 renglones (el país de origen va vacío).
    private const int FieldsWithValue = 21;

    [Fact]
    public void Evaluate_TodoIgual_NoCuentaLosCamposVaciosEnAmbosLados()
    {
        var accuracy = InvoiceAccuracyRule.Evaluate(Invoice(), Invoice());

        (accuracy.EvaluatedFields, accuracy.CorrectFields).ShouldBe((FieldsWithValue, FieldsWithValue));
        accuracy.Mismatches.ShouldBeEmpty();
    }

    [Fact]
    public void Evaluate_MismoNumeroConOtrosDecimales_EsCorrecto()
    {
        var read = Invoice();
        read.Lines.First().UnitPrice = 10.50m;

        InvoiceAccuracyRule.Evaluate(Invoice(), read).Mismatches.ShouldBeEmpty();
    }

    [Fact]
    public void Evaluate_CamposMalLeidos_DiceCualesYEnQueRenglon()
    {
        var read = Invoice();
        read.CurrencyCode = null;
        read.Supplier!.TaxId = "OTRO";
        read.Lines.Last().Quantity = 9m;

        var accuracy = InvoiceAccuracyRule.Evaluate(Invoice(), read);

        accuracy.Mismatches.ShouldBe(
        [
            new FieldMismatch(null, "clave_moneda", "USD", null),
            new FieldMismatch(null, "proveedor_id_fiscal", "SIS900101AB1", "OTRO"),
            new FieldMismatch(2, "cantidad", "2", "9")
        ]);
        accuracy.CorrectFields.ShouldBe(FieldsWithValue - 3);
    }

    [Fact]
    public void Evaluate_ValorInventadoPorElLector_CuentaComoError()
    {
        var read = Invoice();
        read.Lines.First().OriginCountryCode = "FRA";

        var accuracy = InvoiceAccuracyRule.Evaluate(Invoice(), read);

        (accuracy.EvaluatedFields, accuracy.CorrectFields).ShouldBe((FieldsWithValue + 1, FieldsWithValue));
    }

    [Fact]
    public void Evaluate_RenglonFaltante_TodosSusCamposCuentanMal()
    {
        var read = Invoice();
        read.Lines.Remove(read.Lines.Last());

        var accuracy = InvoiceAccuracyRule.Evaluate(Invoice(), read);

        (accuracy.EvaluatedFields, accuracy.Mismatches.Count).ShouldBe((FieldsWithValue, 6));
        accuracy.Mismatches.ShouldAllBe(mismatch => mismatch.LineNumber == 2);
    }

    [Fact]
    public void Evaluate_RenglonDeMas_SusCamposBajanElPorcentaje()
    {
        var read = Invoice();
        read.Lines.Add(Line(3, "P-3", 3m));

        var accuracy = InvoiceAccuracyRule.Evaluate(Invoice(), read);

        (accuracy.EvaluatedFields, accuracy.CorrectFields).ShouldBe((FieldsWithValue + 6, FieldsWithValue));
    }

    [Fact]
    public void Evaluate_SinProveedorLeido_SusCuatroCamposCuentanMal()
    {
        var read = Invoice();
        read.Supplier = null;

        InvoiceAccuracyRule.Evaluate(Invoice(), read).Mismatches.Count.ShouldBe(4);
    }

    [Theory]
    [InlineData(21, 21, "100")]
    [InlineData(9999, 10000, "99.9")]   // con un campo mal nunca se redondea a 100
    [InlineData(0, 21, "0")]
    public void Percentage_TruncaAUnDecimal(int correct, int evaluated, string expected) =>
        InvoiceAccuracyRule.Percentage(correct, evaluated).ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));

    [Fact]
    public void Percentage_SinCamposEvaluados_NoHayPorcentaje() => InvoiceAccuracyRule.Percentage(0, 0).ShouldBeNull();

    private static InvoiceEntity Invoice() => new()
    {
        InvoiceNumber = "A1",
        InvoiceDate = new DateOnly(2026, 2, 10),
        CurrencyCode = "USD",
        IncotermCode = "FOB",
        ValueInCurrency = 31.50m,
        Supplier = new() { Name = "SISLEY", TaxId = "SIS900101AB1", Address = "Av. Vallarta 123", CountryCode = "MEX" },
        Lines = new List<InvoiceLineEntity> { Line(1, "P-1", 1m), Line(2, "P-2", 2m) }
    };

    private static InvoiceLineEntity Line(int id, string partNumber, decimal quantity) => new()
    {
        Id = id, PartNumber = partNumber, Description = "Crema", Quantity = quantity, UnitCode = "6", UnitPrice = 10.5m,
        Amount = quantity * 10.5m
    };
}
