namespace ContabilDesk.Core.Entities;

public sealed class LedgerAccount
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public LedgerAccount Clone() => (LedgerAccount)MemberwiseClone();
}
