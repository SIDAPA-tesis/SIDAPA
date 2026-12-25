using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Exceptions.CustomDeclaration;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>HU-07 (SCRUM-78): qué valores acepta un renglón corregido y cómo se recalcula su importe.</summary>
public static class InvoiceLineRule
{
    // Precisión de las columnas de ope_renglon_factura. Lo que no cabe se rechaza: PostgreSQL lo redondearía sin avisar.
    public const int QuantityDecimals = 3;
    public const int UnitPriceDecimals = 5;
    public const int WeightDecimals = 3;
    public const int AmountDecimals = 2;
    public const decimal MaxQuantity = 99_999_999_999.999m;
    public const decimal MaxUnitPrice = 99_999_999_999.99999m;
    public const decimal MaxWeight = 99_999_999_999.999m;
    public const decimal MaxAmount = 99_999_999_999_999.99m;

    public static void EnsureValid(decimal quantity, decimal unitPrice, string? description, decimal? weightKg)
    {
        if (quantity <= 0)
            throw new InvalidInvoiceLineException("La cantidad debe ser mayor a cero.");
        EnsureFits(quantity, MaxQuantity, QuantityDecimals, "La cantidad");

        if (unitPrice < 0)
            throw new InvalidInvoiceLineException("El precio unitario no puede ser negativo.");
        EnsureFits(unitPrice, MaxUnitPrice, UnitPriceDecimals, "El precio unitario");

        if (weightKg is { } weight)
        {
            if (weight <= 0)
                throw new InvalidInvoiceLineException("El peso debe ser mayor a cero; si no lo conoces, déjalo vacío.");
            EnsureFits(weight, MaxWeight, WeightDecimals, "El peso");
        }

        if (description?.Length > InvoiceReadingRule.MaxDescriptionLength)
            throw new InvalidInvoiceLineException(
                $"La descripción acepta hasta {InvoiceReadingRule.MaxDescriptionLength} caracteres.");

        if (AmountOf(quantity, unitPrice) > MaxAmount)
            throw new InvalidInvoiceLineException("El importe es demasiado grande: revisa la cantidad y el precio unitario.");
    }

    public static decimal AmountOf(decimal quantity, decimal unitPrice) =>
        Math.Round(quantity * unitPrice, AmountDecimals, MidpointRounding.AwayFromZero);

    // Corregir solo la descripción no mueve un importe bien leído: el de la factura puede traer un redondeo propio.
    public static bool ShouldRecalculateAmount(InvoiceLineEntity before, InvoiceLineEntity after) =>
        before.Quantity != after.Quantity
        || before.UnitPrice != after.UnitPrice
        || before.Amount is null
        || (before.FieldConfidence.TryGetValue(InvoiceReadField.Amount, out var confidence)
            && InvoiceReadingRule.IsLowConfidence(confidence));

    private static void EnsureFits(decimal value, decimal max, int decimals, string label)
    {
        if (value > max)
            throw new InvalidInvoiceLineException($"{label} es demasiado grande.");
        if (decimal.Round(value, decimals) != value)
            throw new InvalidInvoiceLineException($"{label} acepta hasta {decimals} decimales.");
    }
}
