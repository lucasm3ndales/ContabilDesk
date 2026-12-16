using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Payroll;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed record PayrollTableSummary(string Title, string Details, string Sources);

public sealed partial class PayrollTablesViewModel(
    IPayrollTablesProvider provider,
    IFilePickerService filePicker,
    IDialogService dialogs,
    NotificationService notifications) : ObservableObject
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    [ObservableProperty]
    private IReadOnlyList<PayrollTableSummary> _tables = [];

    public async Task RefreshAsync()
    {
        try
        {
            Show(await provider.LoadAsync());
        }
        catch (PayrollTablesException exception)
        {
            Tables = [];
            await dialogs.ShowErrorAsync("Revise as tabelas da folha", exception.Message);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível carregar as tabelas da folha.");
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        try
        {
            var paths = await filePicker.PickParametersAsync("Escolher o arquivo de tabelas da folha");

            if (paths.Count == 0 || !await dialogs.ConfirmAsync(
                "Importar tabelas da folha?",
                "As vigências do arquivo substituem as que começam no mesmo mês. Confira os valores antes de usar.",
                "Importar",
                "Cancelar"))
            {
                return;
            }

            foreach (var path in paths)
            {
                Show(await provider.ImportAsync(path));
            }
        }
        catch (PayrollTablesException exception)
        {
            await dialogs.ShowErrorAsync("Arquivo de tabelas inválido", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível importar as tabelas da folha.");
            return;
        }

        await notifications.PublishAsync(NotificationKind.Success, "Tabelas da folha importadas", "Use Recalcular na tela Folha para aplicar.");
    }

    private void Show(IReadOnlyList<PayrollTable> tables) => Tables = tables
        .OrderByDescending(table => table.ValidityStart)
        .Select(table => new PayrollTableSummary(
            $"Vigência: {table.Validity}",
            $"INSS até {MoneyText.Format(table.Inss[^1].Ceiling)} · Dependente {MoneyText.Format(table.DependentDeduction)} · Desconto simplificado {MoneyText.Format(table.SimplifiedDiscount)} · FGTS {Percent(table.FgtsRate)} · Vale-transporte {Percent(table.TransportVoucherRate)}",
            string.Join('\n', table.Sources)))
        .ToList();

    private static string Percent(decimal rate) => (rate * 100).ToString("0.##", Culture) + "%";

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }
}
