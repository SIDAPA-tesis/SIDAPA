using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.infraestructure.Persistence.Configurations.CustomDeclaration.Operative;

public class InvoiceChangeConfiguration : IEntityTypeConfiguration<InvoiceChangeEntity>
{
    public void Configure(EntityTypeBuilder<InvoiceChangeEntity> builder)
    {
        builder.ToTable("ope_cambio_factura");
        builder.HasKey(x => x.Id).HasName("pk_ope_cambio_factura");

        builder.Property(x => x.Id).HasColumnName("id_cambio").UseIdentityAlwaysColumn();
        builder.Property(x => x.InvoiceId).HasColumnName("id_factura");
        builder.Property(x => x.InvoiceLineId).HasColumnName("id_renglon");
        builder.Property(x => x.Field).HasColumnName("campo").HasMaxLength(40);
        builder.Property(x => x.OldValue).HasColumnName("valor_anterior").HasMaxLength(InvoiceChangeRule.MaxValueLength);
        builder.Property(x => x.NewValue).HasColumnName("valor_nuevo").HasMaxLength(InvoiceChangeRule.MaxValueLength);
        builder.Property(x => x.ChangedByUserId).HasColumnName("id_usuario");
        builder.Property(x => x.ChangedAt).HasColumnName("fecha").HasColumnType("timestamp without time zone");

        builder.HasIndex(x => new { x.InvoiceId, x.ChangedAt }).HasDatabaseName("ix_ope_cambio_factura_1");

        builder.HasOne(x => x.Invoice)
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .HasConstraintName("fk_ope_cambio_factura_id_factura")
            .OnDelete(DeleteBehavior.Cascade);

        // Si se borra el renglón, su historial se conserva (queda ligado solo a la factura).
        builder.HasOne(x => x.InvoiceLine)
            .WithMany()
            .HasForeignKey(x => x.InvoiceLineId)
            .HasConstraintName("fk_ope_cambio_factura_id_renglon")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ChangedByUser)
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .HasConstraintName("fk_ope_cambio_factura_id_usuario")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
