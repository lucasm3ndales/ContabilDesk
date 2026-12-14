using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("Companies");

        builder.HasKey(company => company.Id);

        builder.Property(company => company.Cnpj).IsRequired().HasMaxLength(Cnpj.Length);
        builder.HasIndex(company => company.Cnpj).IsUnique();

        builder.Property(company => company.LegalName).IsRequired().HasMaxLength(CompanyService.LegalNameMaxLength);

        builder.Property(company => company.TaxRegime).HasConversion<string>().HasMaxLength(20);
        builder.Property(company => company.Annex).HasConversion<string>().HasMaxLength(3);

        builder.Property(company => company.PresumedProfitRate).HasPrecision(5, 2);
        builder.Property(company => company.Rbt12).HasPrecision(18, 2);
        builder.Property(company => company.BankAccountCode).IsRequired().HasMaxLength(LedgerService.CodeMaxLength);
    }
}
