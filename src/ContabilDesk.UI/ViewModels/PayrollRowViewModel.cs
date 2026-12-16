using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed class PayrollRowViewModel
{
    public PayrollRowViewModel(PayrollRecord record, Action<PayrollRowViewModel> open)
    {
        Record = record;
        OpenCommand = new RelayCommand(() => open(this));
    }

    public PayrollRecord Record { get; }

    public IRelayCommand OpenCommand { get; }

    public string EmployeeName => Record.EmployeeName;

    public string GrossText => MoneyText.Format(Record.GrossPay);

    public string InssText => MoneyText.Format(Record.Inss);

    public string IrrfText => MoneyText.Format(Record.Irrf);

    public string TransportText => MoneyText.Format(Record.TransportVoucher);

    public string NetText => MoneyText.Format(Record.NetPay);

    public string FgtsText => MoneyText.Format(Record.Fgts);

    public bool IsNegative => Record.NetPay < 0;
}
