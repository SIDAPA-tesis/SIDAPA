using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Operative;

public class InvoiceLineIdentificadorConfiguration : IEntityTypeConfiguration<InvoiceLineIdentificadorEntity>
{
    public void Configure(EntityTypeBuilder<InvoiceLineIdentificadorEntity> builder)
    {
        builder.ToTable("ope_identificador_renglon");
        builder.HasKey(x => x.Id).HasName("pk_ope_identificador_renglon");

        builder.Property(x => x.Id).HasColumnName("id_identificador_renglon").UseIdentityAlwaysColumn();
        builder.Property(x => x.InvoiceLineId).HasColumnName("id_renglon");
        builder.Property(x => x.Code).HasColumnName("clave").HasMaxLength(InvoiceLayoutRule.MaxCodeLength);
        builder.Property(x => x.Complement1).HasColumnName("complemento1").HasMaxLength(InvoiceLayoutRule.MaxComplementLength);
        builder.Property(x => x.Complement2).HasColumnName("complemento2").HasMaxLength(InvoiceLayoutRule.MaxComplementLength);
        builder.Property(x => x.Complement3).HasColumnName("complemento3").HasMaxLength(InvoiceLayoutRule.MaxComplementLength);

        builder.HasOne(x => x.InvoiceLine)
            .WithMany(x => x.Identificadores)
            .HasForeignKey(x => x.InvoiceLineId)
            .HasConstraintName("fk_ope_identificador_renglon_id_renglon")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
