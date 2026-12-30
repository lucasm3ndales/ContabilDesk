using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public const int NameMaxLength = 260;
    public const int PathMaxLength = 600;
    public const int MessageMaxLength = 300;

    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");

        builder.HasKey(document => document.Id);

        builder.Property(document => document.OriginalName).IsRequired().HasMaxLength(NameMaxLength);
        builder.Property(document => document.StoredPath).IsRequired().HasMaxLength(PathMaxLength);
        builder.Property(document => document.Sha256Hash).IsRequired().HasMaxLength(64);
        builder.Property(document => document.Message).IsRequired().HasMaxLength(MessageMaxLength);

        builder.Property(document => document.NeedsConference).IsRequired();
        builder.Property(document => document.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(document => document.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(document => document.PreviousStatus).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(document => new { document.PeriodId, document.Sha256Hash }).IsUnique();

        builder.HasOne<Period>().WithMany().HasForeignKey(document => document.PeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}
