using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Catalogs;

public class CurrencyConfiguration : IEntityTypeConfiguration<CurrencyEntity>
{
    public void Configure(EntityTypeBuilder<CurrencyEntity> builder)
    {
        builder.ToTable("cat_moneda");
        builder.HasKey(x => x.Code).HasName("pk_cat_moneda");

        builder.Property(x => x.Code).HasColumnName("clave").HasMaxLength(3).IsFixedLength();
        builder.Property(x => x.Name).HasColumnName("nombre").HasMaxLength(60);
        builder.Property(x => x.IsActive).HasColumnName("vigente");
        builder.Property(x => x.UpdatedOn).HasColumnName("fecha_actualizacion");

        builder.HasData(Apendice5.Select(c => new CurrencyEntity
        {
            Code = c.Code, Name = c.Name, IsActive = true, UpdatedOn = Anexo22Source.PublishedOn
        }));
    }

    // Solo las monedas del juego de prueba (SCRUM-75); falta cargar el resto del Apéndice 5.
    // El peso es MXP en el Anexo 22, no MXN como en el CFDI.
    private static readonly (string Code, string Name)[] Apendice5 = [("USD", "Dólar"), ("EUR", "Euro"), ("MXP", "Peso")];
}
