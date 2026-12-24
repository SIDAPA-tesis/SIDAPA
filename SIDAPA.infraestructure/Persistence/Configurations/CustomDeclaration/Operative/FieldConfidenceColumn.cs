using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Operative;

// Columna confianza_campos (jsonb) de ope_factura y ope_renglon_factura. Se mapea con converter + comparer porque
// Npgsql solo mapea POCOs/diccionarios a jsonb con EnableDynamicJson; el comparer hace que EF detecte cambios al
// diccionario y no solo al reemplazarlo.
internal static class FieldConfidenceColumn
{
    private static readonly JsonSerializerOptions Json = new();

    private static readonly ValueComparer<Dictionary<string, decimal>> Comparer = new(
        (left, right) => left!.Count == right!.Count && !left.Except(right).Any(),
        dictionary => dictionary.Aggregate(0, (hash, pair) => hash ^ HashCode.Combine(pair.Key, pair.Value)),
        dictionary => new Dictionary<string, decimal>(dictionary));

    public static PropertyBuilder<Dictionary<string, decimal>> HasFieldConfidenceColumn(
        this PropertyBuilder<Dictionary<string, decimal>> property) =>
        property
            .HasColumnName("confianza_campos")
            .HasColumnType("jsonb")
            .HasConversion(
                dictionary => JsonSerializer.Serialize(dictionary, Json),
                json => JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, Json) ?? new Dictionary<string, decimal>(),
                Comparer)
            .HasDefaultValueSql("'{}'::jsonb");
}
