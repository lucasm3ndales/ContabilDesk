using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class KeywordRuleConfiguration : IEntityTypeConfiguration<KeywordRule>
{
    public void Configure(EntityTypeBuilder<KeywordRule> builder)
    {
        builder.ToTable("KeywordRules");

        builder.HasKey(rule => rule.Id);

        builder.Property(rule => rule.Keyword).IsRequired().HasMaxLength(LedgerService.KeywordMaxLength);
        builder.Property(rule => rule.Direction).HasConversion<string>().HasMaxLength(10);
        builder.Property(rule => rule.AccountCode).IsRequired().HasMaxLength(LedgerService.CodeMaxLength);

        builder.HasIndex(rule => new { rule.Keyword, rule.Direction }).IsUnique();
    }
}
