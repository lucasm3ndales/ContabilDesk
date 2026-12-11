using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class PeriodConfiguration : IEntityTypeConfiguration<Period>
{
    public void Configure(EntityTypeBuilder<Period> builder)
    {
        builder.ToTable("Periods");

        builder.HasKey(period => period.Id);

        builder.Property(period => period.YearMonth)
            .HasConversion(
                yearMonth => yearMonth.ToString(),
                text => Parse(text))
            .IsRequired()
            .HasMaxLength(7);

        builder.Property(period => period.Status).HasConversion<string>().HasMaxLength(10);

        builder.HasIndex(period => new { period.CompanyId, period.YearMonth }).IsUnique();

        builder.HasOne<Company>().WithMany().HasForeignKey(period => period.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }

    private static YearMonth Parse(string text) => YearMonth.TryParse(text, out var parsed) ? parsed : default;
}
