namespace ContabilDesk.Core.Entities;

public sealed class Company
{
    public int Id { get; set; }

    public string Cnpj { get; set; } = string.Empty;

    public string LegalName { get; set; } = string.Empty;

    public TaxRegime TaxRegime { get; set; }

    public SimplesAnnex? Annex { get; set; }

    public decimal? PresumedProfitRate { get; set; }

    public decimal? Rbt12 { get; set; }

    public string BankAccountCode { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public Company Clone() => (Company)MemberwiseClone();
}
