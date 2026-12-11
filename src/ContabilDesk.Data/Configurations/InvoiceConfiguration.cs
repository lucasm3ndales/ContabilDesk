using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");

        builder.HasKey(invoice => invoice.Id);

        builder.Property(invoice => invoice.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(invoice => invoice.Direction).HasConversion<string>().HasMaxLength(10);
        builder.Property(invoice => invoice.AccessKey).IsRequired().HasMaxLength(60);
        builder.Property(invoice => invoice.Number).IsRequired().HasMaxLength(20);
        builder.Property(invoice => invoice.Series).IsRequired().HasMaxLength(10);
        builder.Property(invoice => invoice.IssuerCnpj).IsRequired().HasMaxLength(14);
        builder.Property(invoice => invoice.IssuerName).IsRequired().HasMaxLength(200);
        builder.Property(invoice => invoice.RecipientCnpj).IsRequired().HasMaxLength(14);
        builder.Property(invoice => invoice.RecipientName).IsRequired().HasMaxLength(200);

        builder.Property(invoice => invoice.TotalAmount).HasPrecision(18, 2);
        builder.Property(invoice => invoice.Icms).HasPrecision(18, 2);
        builder.Property(invoice => invoice.Pis).HasPrecision(18, 2);
        builder.Property(invoice => invoice.Cofins).HasPrecision(18, 2);
        builder.Property(invoice => invoice.Iss).HasPrecision(18, 2);
        builder.Property(invoice => invoice.Ibs).HasPrecision(18, 2);
        builder.Property(invoice => invoice.Cbs).HasPrecision(18, 2);

        builder.HasIndex(invoice => new { invoice.CompanyId, invoice.AccessKey }).IsUnique();
        builder.HasIndex(invoice => invoice.PeriodId);

        builder.HasOne<Document>().WithMany().HasForeignKey(invoice => invoice.DocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(invoice => invoice.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Period>().WithMany().HasForeignKey(invoice => invoice.PeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(invoice => invoice.Items).WithOne().HasForeignKey(item => item.InvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}
