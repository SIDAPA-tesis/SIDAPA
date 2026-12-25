using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Operative;

public class InvoiceLinePermitConfiguration : IEntityTypeConfiguration<InvoiceLinePermitEntity>
{
    public void Configure(EntityTypeBuilder<InvoiceLinePermitEntity> builder)
    {
        builder.ToTable("ope_permiso_renglon");
        builder.HasKey(x => x.Id).HasName("pk_ope_permiso_renglon");

        builder.Property(x => x.Id).HasColumnName("id_permiso_renglon").UseIdentityAlwaysColumn();
        builder.Property(x => x.InvoiceLineId).HasColumnName("id_renglon");
        builder.Property(x => x.Code).HasColumnName("clave").HasMaxLength(InvoiceLayoutRule.MaxCodeLength);
        builder.Property(x => x.DischargeSignature).HasColumnName("firma_descargo").HasMaxLength(InvoiceLayoutRule.MaxPermitTextLength);
        builder.Property(x => x.PermitNumber).HasColumnName("numero_permiso").HasMaxLength(InvoiceLayoutRule.MaxPermitTextLength);
        builder.Property(x => x.ValueInUsd).HasColumnName("valor_dolares").HasPrecision(16, 2);
        builder.Property(x => x.Quantity).HasColumnName("cantidad").HasPrecision(14, 3);

        builder.HasOne(x => x.InvoiceLine)
            .WithMany(x => x.Permits)
            .HasForeignKey(x => x.InvoiceLineId)
            .HasConstraintName("fk_ope_permiso_renglon_id_renglon")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
