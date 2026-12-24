using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Catalogs;

public class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasureEntity>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasureEntity> builder)
    {
        builder.ToTable("cat_unidad_medida");
        builder.HasKey(x => x.Code).HasName("pk_cat_unidad_medida");

        builder.Property(x => x.Code).HasColumnName("clave").HasMaxLength(2);
        builder.Property(x => x.Description).HasColumnName("descripcion").HasMaxLength(60);
        builder.Property(x => x.IsActive).HasColumnName("vigente");
        builder.Property(x => x.UpdatedOn).HasColumnName("fecha_actualizacion");

        builder.HasData(Apendice7.Select((description, index) => new UnitOfMeasureEntity
        {
            Code = (index + 1).ToString(CultureInfo.InvariantCulture),
            Description = description,
            IsActive = true,
            UpdatedOn = Anexo22Source.PublishedOn
        }));
    }

    // La clave es la posición: 1 = Kilo … 22 = Carat.
    private static readonly string[] Apendice7 =
    [
        "Kilo", "Gramo", "Metro lineal", "Metro cuadrado", "Metro cúbico", "Pieza", "Cabeza", "Litro", "Par", "Kilowatt",
        "Millar", "Juego", "Kilowatt/Hora", "Tonelada", "Barril", "Gramo neto", "Decenas", "Cientos", "Docenas", "Caja",
        "Botella", "Carat"
    ];
}
