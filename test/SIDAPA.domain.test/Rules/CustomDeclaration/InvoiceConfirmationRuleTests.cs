using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceConfirmationRule"/>: qué impide confirmar una factura (HU-07 / SCRUM-80).</summary>
public class InvoiceConfirmationRuleTests
{
    [Fact]
    public void EnsureCanConfirm_SoloFaltanDatosOpcionales_LoPermite() =>
        Should.NotThrow(() => InvoiceConfirmationRule.EnsureCanConfirm(Invoice(Line(1))));   // sin proveedor, descripción, país ni peso

    [Fact]
    public void EnsureCanConfirm_TotalYPrecioEnCero_NoCuentanComoVacios()
    {
        var line = Line(1);
        (line.UnitPrice, line.Amount) = (0m, 0m);
        var invoice = Invoice(line);
        invoice.ValueInCurrency = 0m;

        Should.NotThrow(() => InvoiceConfirmationRule.EnsureCanConfirm(invoice));
    }

    [Fact]
    public void EnsureCanConfirm_SinRenglones_LoRechaza() =>
        Should.Throw<InvoiceIncompleteException>(() => InvoiceConfirmationRule.EnsureCanConfirm(Invoice()))
            .Message.ShouldBe("No se puede confirmar: la factura no tiene renglones.");

    [Fact]
    public void EnsureCanConfirm_UnObligatorioVacio_LoRechaza()
    {
        var invoice = Invoice(Line(1));
        invoice.CurrencyCode = null;

        Should.Throw<InvoiceIncompleteException>(() => InvoiceConfirmationRule.EnsureCanConfirm(invoice))
            .Message.ShouldBe("No se puede confirmar: falta 1 dato obligatorio.");
    }

    [Fact]
    public void EnsureCanConfirm_VaciosEnGeneralesYRenglones_LosCuentaJuntos()
    {
        var line = Line(1);
        line.UnitCode = null;
        var invoice = Invoice(line);
        invoice.IncotermCode = null;

        Should.Throw<InvoiceIncompleteException>(() => InvoiceConfirmationRule.EnsureCanConfirm(invoice))
            .Message.ShouldBe("No se puede confirmar: faltan 2 datos obligatorios.");
    }

    [Fact]
    public void MissingFields_DatosGeneralesVacios_LosSenalaTodosSinRenglon() =>
        InvoiceConfirmationRule.MissingFields(new InvoiceEntity { InvoiceNumber = " ", CurrencyCode = "", Lines = [Line(1)] }).ShouldBe(
        [
            new MissingInvoiceField(null, "numero_factura"),
            new MissingInvoiceField(null, "fecha_factura"),
            new MissingInvoiceField(null, "clave_moneda"),
            new MissingInvoiceField(null, "incoterm"),
            new MissingInvoiceField(null, "valor_moneda")
        ]);

    [Fact]
    public void MissingFields_SenalaElRenglonComoSeVeEnPantallaYElDato()
    {
        var empty = new InvoiceLineEntity { Id = 20 };

        // Al revés a propósito: el número sale del orden por id, no del orden en que llegan.
        InvoiceConfirmationRule.MissingFields(Invoice(empty, Line(10))).ShouldBe(
        [
            new MissingInvoiceField(2, "cantidad"),
            new MissingInvoiceField(2, "clave_unidad"),
            new MissingInvoiceField(2, "precio_unitario")
        ]);
    }

    [Fact]
    public void MissingFields_ImporteVacioConCantidadYPrecio_LoSenala()
    {
        var line = Line(1);
        line.Amount = null;

        InvoiceConfirmationRule.MissingFields(Invoice(line)).ShouldBe([new MissingInvoiceField(1, "importe")]);
    }

    private static InvoiceEntity Invoice(params InvoiceLineEntity[] lines) => new()
    {
        InvoiceNumber = "F-1",
        InvoiceDate = new DateOnly(2026, 2, 12),
        CurrencyCode = "USD",
        IncotermCode = "FOB",
        ValueInCurrency = 10m,
        Lines = [.. lines]
    };

    private static InvoiceLineEntity Line(int id) => new() { Id = id, Quantity = 1m, UnitCode = "6", UnitPrice = 10m, Amount = 10m };
}
