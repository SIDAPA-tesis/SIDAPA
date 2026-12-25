using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Operative;

public class SkippedLayoutRowConfiguration : IEntityTypeConfiguration<SkippedLayoutRowEntity>
{
    public void Configure(EntityTypeBuilder<SkippedLayoutRowEntity> builder)
    {
        builder.ToTable("ope_fila_no_cargada");
        builder.HasKey(x => x.Id).HasName("pk_ope_fila_no_cargada");

        builder.Property(x => x.Id).HasColumnName("id_fila_no_cargada").UseIdentityAlwaysColumn();
        builder.Property(x => x.DocumentId).HasColumnName("id_documento");
        builder.Property(x => x.Sheet).HasColumnName("hoja").HasMaxLength(InvoiceLayoutRule.MaxSheetLength);
        builder.Property(x => x.RowNumber).HasColumnName("fila");
        builder.Property(x => x.InvoiceNumber).HasColumnName("numero_factura").HasMaxLength(InvoiceReadingRule.MaxInvoiceNumberLength);
        builder.Property(x => x.LineNumber).HasColumnName("numero_renglon").HasMaxLength(InvoiceReadingRule.MaxInvoiceNumberLength);
        builder.Property(x => x.Reason).HasColumnName("motivo").HasMaxLength(InvoiceLayoutRule.MaxReasonLength);

        builder.HasOne(x => x.Document)
            .WithMany()
            .HasForeignKey(x => x.DocumentId)
            .HasConstraintName("fk_ope_fila_no_cargada_id_documento")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
