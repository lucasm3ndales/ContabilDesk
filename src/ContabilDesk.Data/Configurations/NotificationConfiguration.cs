using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");

        builder.HasKey(notification => notification.Id);

        builder.Property(notification => notification.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(notification => notification.Title).IsRequired().HasMaxLength(NotificationService.TitleMaxLength);
        builder.Property(notification => notification.Message).IsRequired().HasMaxLength(NotificationService.MessageMaxLength);
    }
}
