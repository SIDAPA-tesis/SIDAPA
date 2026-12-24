using SIDAPA.domain.Enums.Core;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>Facturas de una referencia que cuentan (sin las rechazadas), cuántas ya se leyeron y cuántas se confirmaron.</summary>
public sealed record InvoiceProgress(int Total, int Read, int Confirmed);

/// <summary>HU-06 y HU-07: a qué estatus pasa la referencia según el avance de sus facturas.</summary>
public static class InvoiceStatusRule
{
    public static ReferenciaStatusEnum? NextStatus(ReferenciaStatusEnum current, InvoiceProgress progress) => current switch
    {
        _ when progress.Total == 0 => null,
        ReferenciaStatusEnum.EXPEDIENTE_COMPLETO when progress.Read == progress.Total => ReferenciaStatusEnum.FACTURA_LEIDA,
        ReferenciaStatusEnum.FACTURA_LEIDA when progress.Confirmed == progress.Total => ReferenciaStatusEnum.FACTURA_CONFIRMADA,
        _ => null
    };
}
