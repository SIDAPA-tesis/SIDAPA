using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using static SIDAPA.domain.Enums.Core.ReferenciaStatusEnum;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Pruebas de <see cref="InvoiceStatusRule"/>: estatus de la referencia según sus facturas (SCRUM-78).</summary>
public class InvoiceStatusRuleTests
{
    [Theory]
    [InlineData(EXPEDIENTE_COMPLETO, 2, 2, 0, FACTURA_LEIDA)]
    [InlineData(FACTURA_LEIDA, 2, 2, 2, FACTURA_CONFIRMADA)]
    public void NextStatus_TodasListas_AvanzaPorUnaTransicionValida(ReferenciaStatusEnum current, int total, int read, int confirmed,
        ReferenciaStatusEnum expected)
    {
        InvoiceStatusRule.NextStatus(current, new InvoiceProgress(total, read, confirmed)).ShouldBe(expected);
        ReferenciaStatusFlow.CanChange(current, expected).ShouldBeTrue();
    }

    [Theory]
    [InlineData(EXPEDIENTE_COMPLETO, 2, 1, 1)]   // falta leer una
    [InlineData(FACTURA_LEIDA, 2, 2, 1)]         // falta confirmar una
    [InlineData(EXPEDIENTE_COMPLETO, 0, 0, 0)]   // sin facturas no hay nada leído
    [InlineData(EN_REVISION, 1, 1, 1)]           // el expediente todavía no está completo
    [InlineData(FACTURA_CONFIRMADA, 1, 1, 1)]
    public void NextStatus_FaltaAlgoONoToca_NoCambia(ReferenciaStatusEnum current, int total, int read, int confirmed) =>
        InvoiceStatusRule.NextStatus(current, new InvoiceProgress(total, read, confirmed)).ShouldBeNull();
}
