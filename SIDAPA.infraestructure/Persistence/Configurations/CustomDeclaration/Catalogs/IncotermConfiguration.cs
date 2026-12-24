using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Catalogs;

public class IncotermConfiguration : IEntityTypeConfiguration<IncotermEntity>
{
    public void Configure(EntityTypeBuilder<IncotermEntity> builder)
    {
        builder.ToTable("cat_incoterm");
        builder.HasKey(x => x.Code).HasName("pk_cat_incoterm");

        builder.Property(x => x.Code).HasColumnName("clave").HasMaxLength(3).IsFixedLength();
        builder.Property(x => x.Description).HasColumnName("descripcion").HasMaxLength(150);
        builder.Property(x => x.Group).HasColumnName("grupo").HasMaxLength(60);
        builder.Property(x => x.IsActive).HasColumnName("vigente");
        builder.Property(x => x.UpdatedOn).HasColumnName("fecha_actualizacion");

        builder.HasData(Apendice14.Select(i => new IncotermEntity
        {
            Code = i.Code, Description = i.Description, Group = i.Group, IsActive = true, UpdatedOn = Anexo22Source.PublishedOn
        }));
    }

    private static readonly (string Code, string Group, string Description)[] Apendice14 =
    [
        ("CFR", "C", "Coste y flete (puerto de destino convenido)."),
        ("CIF", "C", "Coste, seguro y flete (puerto de destino convenido)."),
        ("CPT", "C", "Transporte pagado hasta (el lugar de destino convenido)."),
        ("CIP", "C", "Transporte y seguro pagados hasta (lugar de destino convenido)."),
        ("DAP", "D", "Entregada en lugar."),
        ("DDP", "D", "Entregada derechos pagados (lugar de destino convenido)."),
        ("DPU", "D", "Entregada y descargada en el lugar acordado."),
        ("EXW", "E", "En fabrica (lugar convenido)."),
        ("FCA", "F", "Franco transportista (lugar designado)."),
        ("FAS", "F", "Franco al costado del buque (puerto de carga convenido)."),
        ("FOB", "F", "Franco a bordo (puerto de carga convenido).")
    ];
}
