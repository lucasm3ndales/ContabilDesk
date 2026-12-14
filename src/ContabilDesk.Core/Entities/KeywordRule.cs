using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Core.Entities;

public sealed class KeywordRule
{
    public int Id { get; set; }

    public string Keyword { get; set; } = string.Empty;

    public RuleDirection Direction { get; set; }

    public string AccountCode { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public KeywordRule Clone() => (KeywordRule)MemberwiseClone();
}
