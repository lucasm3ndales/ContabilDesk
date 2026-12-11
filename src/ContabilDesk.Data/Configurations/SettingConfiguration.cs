using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.ToTable("Settings");

        builder.HasKey(setting => setting.Key);

        builder.Property(setting => setting.Key).HasMaxLength(100);
        builder.Property(setting => setting.Value).IsRequired().HasMaxLength(500);
    }
}
