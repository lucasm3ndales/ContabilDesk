using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class ObligationDeliveryConfiguration : IEntityTypeConfiguration<ObligationDelivery>
{
    public void Configure(EntityTypeBuilder<ObligationDelivery> builder)
    {
        builder.ToTable("ObligationDeliveries");

        builder.HasKey(delivery => delivery.Id);

        builder.Property(delivery => delivery.Code).IsRequired().HasMaxLength(ObligationLimits.CodeMaxLength);
        builder.Property(delivery => delivery.Name).IsRequired().HasMaxLength(ObligationLimits.NameMaxLength);
        builder.Property(delivery => delivery.Area).HasConversion<string>().HasMaxLength(20);
        builder.Property(delivery => delivery.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(delivery => delivery.ReceiptName).IsRequired().HasMaxLength(ObligationService.ReceiptNameMaxLength);
        builder.Property(delivery => delivery.ReceiptPath).IsRequired().HasMaxLength(400);
        builder.Property(delivery => delivery.Note).IsRequired().HasMaxLength(ObligationService.NoteMaxLength);

        builder.HasIndex(delivery => new { delivery.PeriodId, delivery.Code }).IsUnique();

        builder.HasOne<Period>().WithMany().HasForeignKey(delivery => delivery.PeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}
