using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public class SettingsViewTests
{
    private readonly TestContext _context = new();

    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static List<T> Visible<T>(Window window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible).ToList();

    private async Task<MainWindow> OpenAsync()
    {
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.MainWindow.NavigateAsync(PageKeys.Settings, "Configurações");
        Render();
        return window;
    }

    private static void SelectTab(Window window, int index)
    {
        Visible<TabControl>(window).Single().SelectedIndex = index;
        Render();
    }

    [AvaloniaFact]
    public async Task Tabs_AreTheFiveSettingsAreas()
    {
        var window = await OpenAsync();

        Visible<TabItem>(window).Select(tab => tab.Header).Should().Equal("Geral", "Plano de contas", "Regras de classificação", "Contas dos lançamentos", "Tabelas da folha");
    }

    [AvaloniaTheory]
    [InlineData(1, "Editar conta", "Inativar conta", 5)]
    [InlineData(2, "Editar regra", "Inativar regra", 3)]
    public async Task ListRows_HaveLabelledIconActions(int tab, string edit, string inactivate, int rows)
    {
        var window = await OpenAsync();

        SelectTab(window, tab);

        var labels = Visible<IconOnlyButton>(window).Select(button => button.Label).ToList();
        labels.Count(label => label == edit).Should().Be(rows);
        labels.Count(label => label == inactivate).Should().Be(rows);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Form_EnterSavesAndEscapeGoesBack(bool saves)
    {
        var window = await OpenAsync();
        _context.Preferences.NewAccountCommand.Execute(null);
        Render();
        var form = (AccountFormViewModel)_context.Preferences.Form!;
        var required = Visible<FormField>(window).Count(field => field.IsRequired);

        if (saves)
        {
            form.Code = "9.9";
            form.Name = "Condomínio";
        }

        Visible<TextBox>(window)[0].Focus();
        window.KeyPressQwerty(saves ? PhysicalKey.Enter : PhysicalKey.Escape, RawInputModifiers.None);
        Render();

        required.Should().Be(2);
        _context.Preferences.Form.Should().BeNull();
        _context.LedgerRepository.StoredAccounts.Any(account => account.Code == "9.9").Should().Be(saves);
    }

    [AvaloniaFact]
    public async Task RuleForm_ShowsTheCurrentAccountAndDirection()
    {
        var window = await OpenAsync();
        SelectTab(window, 2);
        _context.Preferences.Rules.Single(row => row.Keyword == "ALUGUEL").EditCommand.Execute(null);
        Render();

        var combos = Visible<ComboBox>(window).Select(combo => combo.SelectedItem?.ToString())
            .Concat(Visible<SearchSelect>(window).Select(select => select.SelectedItem?.ToString()))
            .ToList();

        combos.Should().Contain("Débito (saída de dinheiro)").And.Contain($"{FakeAccountingTablesProvider.Rent} · Aluguel");
    }

    [AvaloniaFact]
    public async Task PostingCombos_KeepTheSelectionAfterTheListsReload()
    {
        var window = await OpenAsync();
        SelectTab(window, 3);
        var before = Visible<SearchSelect>(window).Select(select => select.Text).ToList();
        _context.Preferences.NewAccountCommand.Execute(null);
        Render();
        var form = (AccountFormViewModel)_context.Preferences.Form!;
        form.Code = "9.9";
        form.Name = "Condomínio";

        await _context.Preferences.SaveCommand.ExecuteAsync(null);
        Render();

        before.Should().HaveCount(3).And.OnlyContain(text => text.Contains(" · "));
        Visible<SearchSelect>(window).Select(select => select.Text).Should().Equal(before);
        _context.Preferences.HasPostingChanges.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task LookupSwitchOff_HidesTheSearchButtonInTheCompanyForm()
    {
        var window = await OpenAsync();
        Visible<CheckBox>(window).Single().IsChecked = false;
        Render();

        await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
        _context.Companies.NewCompanyCommand.Execute(null);
        Render();

        Visible<IconButton>(window).Select(button => button.Content).Should().Contain("Salvar").And.NotContain("Buscar dados");
    }
}
