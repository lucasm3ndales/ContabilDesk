using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Payroll;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class PayrollRecordConfiguration : IEntityTypeConfiguration<PayrollRecord>
{
    public void Configure(EntityTypeBuilder<PayrollRecord> builder)
    {
        builder.ToTable("PayrollRecords");

        builder.HasKey(record => record.Id);

        builder.Property(record => record.EmployeeName).IsRequired().HasMaxLength(PayrollReader.EmployeeNameMaxLength);
        builder.Property(record => record.TableValidity).IsRequired().HasMaxLength(30);

        foreach (var property in typeof(PayrollRecord).GetProperties().Where(property => property.PropertyType == typeof(decimal)))
        {
            builder.Property(property.Name).HasPrecision(18, 2);
        }

        builder.HasIndex(record => record.PeriodId);
        builder.HasIndex(record => record.DocumentId);

        builder.HasOne<Document>().WithMany().HasForeignKey(record => record.DocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Period>().WithMany().HasForeignKey(record => record.PeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}
