using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Catalogs;

public class CountryConfiguration : IEntityTypeConfiguration<CountryEntity>
{
    public void Configure(EntityTypeBuilder<CountryEntity> builder)
    {
        builder.ToTable("cat_pais");
        builder.HasKey(x => x.Code).HasName("pk_cat_pais");

        builder.Property(x => x.Code).HasColumnName("clave_m3").HasMaxLength(3).IsFixedLength();
        builder.Property(x => x.FiiiCode).HasColumnName("clave_fiii").HasMaxLength(2).IsFixedLength();
        builder.Property(x => x.Name).HasColumnName("nombre").HasMaxLength(120);
        builder.Property(x => x.IsActive).HasColumnName("vigente");
        builder.Property(x => x.UpdatedOn).HasColumnName("fecha_actualizacion");

        builder.HasIndex(x => x.FiiiCode).IsUnique().HasDatabaseName("uq_cat_pais_1");

        builder.HasData(Apendice4.Select(c => new CountryEntity
        {
            Code = c.Code, FiiiCode = c.FiiiCode, Name = c.Name, IsActive = true, UpdatedOn = Anexo22Source.PublishedOn
        }));
    }

    // Solo los países del juego de prueba y de TestData (SCRUM-75); falta cargar el resto del Apéndice 4.
    // La clave FIII no es la ISO de dos letras.
    private static readonly (string Code, string FiiiCode, string Name)[] Apendice4 =
    [
        ("MEX", "N3", "México (Estados Unidos Mexicanos)"),
        ("USA", "G8", "Estados Unidos de América"),
        ("FRA", "H5", "Francia (República Francesa)")
    ];
}
