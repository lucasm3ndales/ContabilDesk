using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record PayrollLine(string Name, string Value, bool IsTotal = false);

public sealed record PayrollSection(string Title, IReadOnlyList<PayrollLine> Lines);

public sealed class PayrollDetailViewModel
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    public PayrollDetailViewModel(PayrollRecord record, string context, Action close)
    {
        Title = record.EmployeeName;
        Context = context;
        CloseCommand = new RelayCommand(close);
        TableText = record.IsOutsideValidity
            ? $"Calculado com a tabela de {record.TableValidity}, fora da vigência deste mês."
            : $"Calculado com a tabela de {record.TableValidity}.";

        Sections =
        [
            new("Proventos",
            [
                new("Salário base", MoneyText.Format(record.Salary)),
                new($"Horas extras 50% ({Quantity(record.Overtime50Hours)} h)", MoneyText.Format(record.Overtime50Pay)),
                new($"Horas extras 100% ({Quantity(record.Overtime100Hours)} h)", MoneyText.Format(record.Overtime100Pay)),
                new("Outros proventos", MoneyText.Format(record.OtherEarnings)),
                new($"Faltas ({Quantity(record.Absences)} dia(s))", MoneyText.Format(-record.AbsenceAmount)),
                new("Bruto", MoneyText.Format(record.GrossPay), IsTotal: true)
            ]),
            new("Imposto de renda",
            [
                new(record.UsesSimplifiedDiscount ? "Desconto simplificado" : $"INSS e {record.Dependents} dependente(s)", MoneyText.Format(-record.IrrfDeduction)),
                new("Base de cálculo", MoneyText.Format(record.IrrfBase)),
                new("Imposto pela tabela", MoneyText.Format(record.IrrfBeforeReduction)),
                new("Redução mensal", MoneyText.Format(-record.IrrfReduction)),
                new("IRRF retido", MoneyText.Format(record.Irrf), IsTotal: true)
            ]),
            new("Líquido",
            [
                new("Bruto", MoneyText.Format(record.GrossPay)),
                new("INSS", MoneyText.Format(-record.Inss)),
                new("IRRF", MoneyText.Format(-record.Irrf)),
                new("Vale-transporte", MoneyText.Format(-record.TransportVoucher)),
                new("Outros descontos", MoneyText.Format(-record.OtherDiscounts)),
                new("Líquido a pagar", MoneyText.Format(record.NetPay), IsTotal: true)
            ]),
            new("Encargo da empresa",
            [
                new("FGTS do mês", MoneyText.Format(record.Fgts), IsTotal: true)
            ])
        ];
    }

    public string Title { get; }

    public string Context { get; }

    public string TableText { get; }

    public IReadOnlyList<PayrollSection> Sections { get; }

    public IRelayCommand CloseCommand { get; }

    private static string Quantity(decimal value) => value.ToString("0.##", Culture);
}
