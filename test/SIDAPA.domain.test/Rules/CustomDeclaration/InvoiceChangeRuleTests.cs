using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary><see cref="InvoiceChangeRule"/>: qué datos de una factura leída cambió el Capturador (SCRUM-79 · HU-07).</summary>
public class InvoiceChangeRuleTests
{
    private static InvoiceLineEntity Line() => new()
    {
        Id = 3,
        InvoiceId = 1,
        PartNumber = "SIS-001",
        Description = "Crema hidratante",
        Quantity = 10m,
        UnitCode = "6",
        UnitPrice = 125.50m,
        Amount = 1255.00m,
        OriginCountryCode = "FRA"
    };

    private static InvoiceLineEntity Copy(InvoiceLineEntity line) => new()
    {
        Id = line.Id,
        InvoiceId = line.InvoiceId,
        PartNumber = line.PartNumber,
        Description = line.Description,
        Quantity = line.Quantity,
        UnitCode = line.UnitCode,
        UnitPrice = line.UnitPrice,
        Amount = line.Amount,
        OriginCountryCode = line.OriginCountryCode
    };

    private static InvoiceEntity Invoice() => new()
    {
        Id = 1,
        InvoiceNumber = "2602004783",
        InvoiceDate = new DateOnly(2026, 11, 28),
        CurrencyCode = "USD",
        IncotermCode = "FOB",
        ValueInCurrency = 166320.40m
    };

    [Fact]
    public void LineChanges_SinCambios_NoRegresaNada()
    {
        var before = Line();

        var changes = InvoiceChangeRule.LineChanges(before, Copy(before));

        changes.ShouldBeEmpty();
    }

    [Fact]
    public void LineChanges_CapturaElPeso_LoRegistraDesdeVacio()
    {
        var before = Line();
        var after = Copy(before);
        after.WeightKg = 12.5m;

        InvoiceChangeRule.LineChanges(before, after).ShouldBe([new FieldChange("peso", null, "12.5")]);
    }

    [Fact]
    public void LineChanges_CorrigePrecioEImporte_RegresaAmbosConValorAntesYDespues()
    {
        var before = Line();
        var after = Copy(before);
        after.UnitPrice = 126m;
        after.Amount = 1260m;

        var changes = InvoiceChangeRule.LineChanges(before, after);

        changes.ShouldBe([
            new FieldChange("precio_unitario", "125.5", "126"),
            new FieldChange("importe", "1255", "1260")
        ], ignoreOrder: false);
    }

    [Fact]
    public void LineChanges_MismoNumeroConOtrosDecimales_NoEsCambio()
    {
        var before = Line();
        var after = Copy(before);
        after.UnitPrice = 125.500m;   // 125.50 y 125.500 son el mismo precio

        InvoiceChangeRule.LineChanges(before, after).ShouldBeEmpty();
    }

    [Fact]
    public void LineChanges_CambiaElNumeroDeParte_LoRegresaConSuColumna()
    {
        var before = Line();
        var after = Copy(before);
        after.PartNumber = "SIS-002";

        var change = InvoiceChangeRule.LineChanges(before, after).ShouldHaveSingleItem();

        change.ShouldBe(new FieldChange("numero_parte", "SIS-001", "SIS-002"));
    }

    [Fact]
    public void LineChanges_TextoSoloCambiaMayusculas_SiEsCambio()
    {
        var before = Line();
        var after = Copy(before);
        after.OriginCountryCode = "fra";

        var change = InvoiceChangeRule.LineChanges(before, after).ShouldHaveSingleItem();

        change.ShouldBe(new FieldChange("clave_pais_origen", "FRA", "fra"));
    }

    [Fact]
    public void LineChanges_DescripcionMasLargaQueLaColumna_SeRecortaA300()
    {
        var before = Line();
        var after = Copy(before);
        after.Description = new string('x', InvoiceChangeRule.MaxValueLength + 1);   // límite + 1

        var change = InvoiceChangeRule.LineChanges(before, after).ShouldHaveSingleItem();

        change.NewValue!.Length.ShouldBe(InvoiceChangeRule.MaxValueLength);
    }

    [Fact]
    public void HeaderChanges_CorrigeFechaYTotal_RegresaFechaIsoYNumeroSinCerosDeMas()
    {
        var before = Invoice();
        var after = Invoice();
        after.InvoiceDate = new DateOnly(2026, 11, 29);
        after.ValueInCurrency = 166330.40m;

        var changes = InvoiceChangeRule.HeaderChanges(before, after);

        changes.ShouldBe([
            new FieldChange("fecha_factura", "2026-11-28", "2026-11-29"),
            new FieldChange("valor_moneda", "166320.4", "166330.4")
        ], ignoreOrder: false);
    }

    [Fact]
    public void HeaderChanges_SinCambios_NoRegresaNada() =>
        InvoiceChangeRule.HeaderChanges(Invoice(), Invoice()).ShouldBeEmpty();
}
