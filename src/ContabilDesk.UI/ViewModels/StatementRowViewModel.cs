using System.Globalization;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed class StatementRowViewModel(StatementEntry entry)
{
    public StatementEntry Entry { get; } = entry;

    public string DateText => Entry.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public string Description => Entry.Description;

    public string KindText => Entry.Kind == StatementEntryKind.Credit ? "Crédito" : "Débito";

    public decimal SignedAmount => Entry.Kind == StatementEntryKind.Credit ? Entry.Amount : -Entry.Amount;

    public string AmountText => (Entry.Kind == StatementEntryKind.Credit ? string.Empty : "- ") + MoneyText.Format(Entry.Amount);

    public bool IsClassified => Entry.Classification != StatementClassification.None;

    public NoticeKind ClassificationKind => IsClassified ? NoticeKind.Success : NoticeKind.Warning;

    public string CategoryText => Entry.Category.Length == 0 ? "Ainda não conciliado" : Entry.Category;

    public string AccountText => Entry.AccountCode;

    public string SourceText => Entry.Source == StatementSource.Ofx ? "OFX" : "PDF, conferir";

    public bool IsUncertain => Entry.IsUncertain;

    public string UncertainText => "Sinal incerto: crédito ou débito deduzido pelo histórico. Confira no extrato.";
}
