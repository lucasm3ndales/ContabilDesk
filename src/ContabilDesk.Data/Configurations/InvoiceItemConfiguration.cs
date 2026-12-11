using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class InvoiceItemConfiguration : IEntityTypeConfiguration<InvoiceItem>
{
    public void Configure(EntityTypeBuilder<InvoiceItem> builder)
    {
        builder.ToTable("InvoiceItems");

        builder.HasKey(item => item.Id);

        builder.Property(item => item.Description).IsRequired().HasMaxLength(2000);
        builder.Property(item => item.Ncm).IsRequired().HasMaxLength(8);
        builder.Property(item => item.Cfop).IsRequired().HasMaxLength(4);
        builder.Property(item => item.Quantity).HasPrecision(18, 4);
        builder.Property(item => item.UnitPrice).HasPrecision(18, 10);
        builder.Property(item => item.TotalAmount).HasPrecision(18, 2);
    }
}
