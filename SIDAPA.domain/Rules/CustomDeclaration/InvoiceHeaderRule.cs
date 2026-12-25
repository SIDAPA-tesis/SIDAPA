using SIDAPA.domain.Exceptions.CustomDeclaration;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>
/// HU-07 (SCRUM-80): qué valores aceptan los datos generales corregidos. Un dato vacío se acepta al guardar, para poder
/// corregir los demás; quien lo exige es <see cref="InvoiceConfirmationRule"/>.
/// </summary>
public static class InvoiceHeaderRule
{
    public static void EnsureValid(string? invoiceNumber, decimal? total)
    {
        if (invoiceNumber?.Length > InvoiceReadingRule.MaxInvoiceNumberLength)
            throw new InvalidInvoiceHeaderException(
                $"El número de factura acepta hasta {InvoiceReadingRule.MaxInvoiceNumberLength} caracteres.");

        // Cero sí es válido: un CFDI de traslado se emite con total 0.
        if (total < 0)
            throw new InvalidInvoiceHeaderException("El total no puede ser negativo.");
        if (total > InvoiceLineRule.MaxAmount)
            throw new InvalidInvoiceHeaderException("El total es demasiado grande.");
        if (total is { } value && decimal.Round(value, InvoiceLineRule.AmountDecimals) != value)
            throw new InvalidInvoiceHeaderException($"El total acepta hasta {InvoiceLineRule.AmountDecimals} decimales.");
    }
}
