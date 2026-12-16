using System.Globalization;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed class HistoryRowViewModel(HistoryEntry entry)
{
    public ProcessingRun Run { get; } = entry.Run;

    public string ExecutedText => Run.ExecutedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    public string CompanyName { get; } = entry.Company.LegalName.Trim();

    public string PeriodText { get; } = $"{entry.Period.YearMonth.Month:00}/{entry.Period.YearMonth.Year}";

    public string ActionText => Run.Kind switch
    {
        RunKind.Import => "Envio",
        RunKind.Trash => "Lixeira",
        RunKind.Restore => "Restauração",
        RunKind.Move => "Mudança de mês",
        RunKind.Reconciliation => "Conciliação",
        RunKind.Payroll => "Folha",
        RunKind.ReviewExport => "Revisão",
        _ => "Obrigação"
    };

    public string OriginText => Run.Origin == RunOrigin.Agent ? "Agente" : "Usuário";

    public string ResultText => Run.IsSuccess ? "Concluído" : "Com erro";

    public NoticeKind ResultKind => Run.IsSuccess ? NoticeKind.Success : NoticeKind.Error;

    public string Message => Run.Message;
}
