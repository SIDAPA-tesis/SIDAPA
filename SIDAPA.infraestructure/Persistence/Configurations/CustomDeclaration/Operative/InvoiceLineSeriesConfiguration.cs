using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Operative;

public class InvoiceLineSeriesConfiguration : IEntityTypeConfiguration<InvoiceLineSeriesEntity>
{
    public void Configure(EntityTypeBuilder<InvoiceLineSeriesEntity> builder)
    {
        builder.ToTable("ope_serie_renglon");
        builder.HasKey(x => x.Id).HasName("pk_ope_serie_renglon");

        builder.Property(x => x.Id).HasColumnName("id_serie_renglon").UseIdentityAlwaysColumn();
        builder.Property(x => x.InvoiceLineId).HasColumnName("id_renglon");
        builder.Property(x => x.Brand).HasColumnName("marca").HasMaxLength(InvoiceLayoutRule.MaxSeriesTextLength);
        builder.Property(x => x.Model).HasColumnName("modelo").HasMaxLength(InvoiceLayoutRule.MaxSeriesTextLength);
        builder.Property(x => x.Submodel).HasColumnName("submodelo").HasMaxLength(InvoiceLayoutRule.MaxSeriesTextLength);
        builder.Property(x => x.SerialNumber).HasColumnName("numero_serie").HasMaxLength(InvoiceLayoutRule.MaxSeriesTextLength);

        builder.HasOne(x => x.InvoiceLine)
            .WithMany(x => x.Series)
            .HasForeignKey(x => x.InvoiceLineId)
            .HasConstraintName("fk_ope_serie_renglon_id_renglon")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
