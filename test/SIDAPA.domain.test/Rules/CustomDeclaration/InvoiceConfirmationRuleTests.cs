using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceConfirmationRule"/>: qué impide confirmar una factura (HU-07 / SCRUM-78).</summary>
public class InvoiceConfirmationRuleTests
{
    [Fact]
    public void EnsureCanConfirm_SoloFaltanDatosOpcionales_LoPermite() =>
        Should.NotThrow(() => InvoiceConfirmationRule.EnsureCanConfirm([Line(1)]));

    [Fact]
    public void EnsureCanConfirm_SinRenglones_LoRechaza() =>
        Should.Throw<InvoiceIncompleteException>(() => InvoiceConfirmationRule.EnsureCanConfirm([]))
            .Message.ShouldBe("No se puede confirmar: la factura no tiene renglones.");

    [Fact]
    public void EnsureCanConfirm_VariosObligatoriosVacios_DiceCuantos()
    {
        var line = Line(1);
        line.Quantity = null;
        line.UnitPrice = null;

        Should.Throw<InvoiceIncompleteException>(() => InvoiceConfirmationRule.EnsureCanConfirm([line]))
            .Message.ShouldBe("No se puede confirmar: faltan 2 datos obligatorios.");
    }

    [Fact]
    public void MissingFields_SenalaElRenglonComoSeVeEnPantallaYElDato()
    {
        var empty = new InvoiceLineEntity { Id = 20 };

        // Al revés a propósito: el número sale del orden por id, no del orden en que llegan.
        InvoiceConfirmationRule.MissingFields([empty, Line(10)]).ShouldBe(
        [
            new MissingLineField(2, "cantidad"),
            new MissingLineField(2, "clave_unidad"),
            new MissingLineField(2, "precio_unitario")
        ]);
    }

    private static InvoiceLineEntity Line(int id) => new() { Id = id, Quantity = 1m, UnitCode = "6", UnitPrice = 10m };
}
