using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public class MainWindowTests
{
    private readonly TestContext _context = new();

    private async Task<MainWindow> ShowWindowAsync()
    {
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaFact]
    public async Task Window_StartsOnCompaniesPage()
    {
        var window = await ShowWindowAsync();

        window.GetVisualDescendants().OfType<CompaniesView>().Should().ContainSingle();
        window.GetVisualDescendants().OfType<SelectionBarView>().Single().IsEffectivelyVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task ClosingPage_ShowsSelectionBar()
    {
        await _context.AddCompanyAsync();
        var window = await ShowWindowAsync();

        await _context.MainWindow.NavigateAsync(PageKeys.Closing, "Folha");
        Dispatcher.UIThread.RunJobs();

        window.GetVisualDescendants().OfType<SelectionBarView>().Single().IsEffectivelyVisible.Should().BeTrue();
        window.GetVisualDescendants().OfType<PlaceholderPageView>().Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task CompanyForm_MarksRequiredFieldsAndShowsHint()
    {
        var window = await ShowWindowAsync();

        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.SelectedRegime = RegimeOption.Find(ContabilDesk.Core.Entities.TaxRegime.SimplesNacional);
        Dispatcher.UIThread.RunJobs();

        var fields = window.GetVisualDescendants().OfType<FormField>().Where(field => field.IsEffectivelyVisible).ToList();
        fields.Where(field => field.IsRequired).Select(field => field.Label)
            .Should().Equal("CNPJ", "Razão social", "Regime tributário");
        fields.Where(field => !field.IsRequired).Select(field => field.Label)
            .Should().Equal("Anexo do Simples Nacional", "RBT12 (receita bruta dos últimos 12 meses)", "Conta do banco nos lançamentos");
        window.GetVisualDescendants().OfType<RequiredHint>().Single().IsEffectivelyVisible.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task CompanyForm_ActionButtonsHaveIcons()
    {
        var window = await ShowWindowAsync();

        _context.Companies.NewCompanyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var buttons = window.GetVisualDescendants().OfType<IconButton>().Where(button => button.IsEffectivelyVisible).ToList();
        buttons.Select(button => button.Content).Should().Contain(["Salvar", "Voltar para Empresas"]).And.NotContain("Cancelar");
        buttons.Should().OnlyContain(button => button.GetVisualDescendants().OfType<FluentAvalonia.UI.Controls.FASymbolIcon>().Any());
    }

    [AvaloniaFact]
    public async Task ClosingPage_WithoutCompaniesShowsWarningNoticeThatOpensCompanies()
    {
        var window = await ShowWindowAsync();

        await _context.MainWindow.NavigateAsync(PageKeys.Closing, "Folha");
        Dispatcher.UIThread.RunJobs();

        var notice = window.GetVisualDescendants().OfType<SelectionBarView>().Single()
            .GetVisualDescendants().OfType<Notice>().Single(candidate => candidate.IsEffectivelyVisible);
        notice.Kind.Should().Be(NoticeKind.Warning);

        _context.MainWindow.OpenCompaniesCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        _context.MainWindow.CurrentPage.Should().BeSameAs(_context.Companies);
        window.GetVisualDescendants().OfType<FluentAvalonia.UI.Controls.FANavigationView>().Single()
            .SelectedItem.Should().BeOfType<FluentAvalonia.UI.Controls.FANavigationViewItem>()
            .Which.Tag.Should().Be(PageKeys.Companies);
    }

    [AvaloniaFact]
    public async Task Companies_WithoutRegistryShowsInfoNoticeWithoutAction()
    {
        var window = await ShowWindowAsync();

        var notices = window.GetVisualDescendants().OfType<CompaniesView>().Single()
            .GetVisualDescendants().OfType<Notice>().Where(candidate => candidate.IsEffectivelyVisible).ToList();

        var notice = notices.Should().ContainSingle().Subject;
        notice.Kind.Should().Be(NoticeKind.Info);
        notice.Title.Should().Be("Nenhuma empresa cadastrada");
        notice.Content.Should().BeNull();
    }

    [AvaloniaFact]
    public async Task CompanyForm_CnpjFieldDoesNotTruncatePastedText()
    {
        var window = await ShowWindowAsync();

        _context.Companies.NewCompanyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var cnpjBox = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.PlaceholderText == "00.000.000/0000-00");
        cnpjBox.MaxLength.Should().Be(0);
    }

    [AvaloniaFact]
    public async Task CompanyForm_EscapeCancelsAndEnterSaves()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var cnpjBox = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.PlaceholderText == "00.000.000/0000-00");
        cnpjBox.Focus();

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        _context.Companies.IsListing.Should().BeTrue();

        _context.Companies.NewCompanyCommand.Execute(null);
        var form = _context.Companies.Form!;
        form.CnpjText = "11.222.333/0001-81";
        form.LegalName = "Padaria";
        form.SelectedRegime = RegimeOption.Find(ContabilDesk.Core.Entities.TaxRegime.LucroReal);
        Dispatcher.UIThread.RunJobs();
        window.GetVisualDescendants().OfType<TextBox>().Single(box => box.PlaceholderText == "00.000.000/0000-00").Focus();

        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Task.Delay(100);
        Dispatcher.UIThread.RunJobs();

        _context.Companies.IsListing.Should().BeTrue();
        _context.Repository.Stored.Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task CompanyForm_EnterOnLookupButtonSearchesInsteadOfSaving()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        var form = _context.Companies.Form!;
        form.CnpjText = "11.222.333/0001-81";
        form.LegalName = "Padaria";
        form.SelectedRegime = RegimeOption.Find(ContabilDesk.Core.Entities.TaxRegime.LucroReal);
        Dispatcher.UIThread.RunJobs();
        var lookupButton = window.GetVisualDescendants().OfType<IconButton>().Single(button => button.IsEffectivelyVisible && Equals(button.Content, "Buscar dados"));
        lookupButton.Focus();

        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Task.Delay(100);
        Dispatcher.UIThread.RunJobs();

        _context.Lookup.Calls.Should().ContainSingle();
        _context.Companies.IsEditing.Should().BeTrue();
        _context.Repository.Stored.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task CompanyForm_EscapeWithOpenRegimeListClosesOnlyTheList()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var regimeBox = window.GetVisualDescendants().OfType<ComboBox>().First(box => box.IsEffectivelyVisible && box.PlaceholderText == "Selecione o regime");
        regimeBox.Focus();
        regimeBox.IsDropDownOpen = true;
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        regimeBox.IsDropDownOpen.Should().BeFalse();
        _context.Companies.IsEditing.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task CompanyForm_LookupButtonIsDisabledUntilCnpjIsValid()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var lookupButton = window.GetVisualDescendants().OfType<IconButton>().Single(button => button.IsEffectivelyVisible && Equals(button.Content, "Buscar dados"));

        lookupButton.IsEffectivelyEnabled.Should().BeFalse();

        _context.Companies.Form!.CnpjText = "11.222.333/0001-81";
        Dispatcher.UIThread.RunJobs();

        lookupButton.IsEffectivelyEnabled.Should().BeTrue();
    }

    private async Task<(MainWindow Window, TextBox CnpjBox)> OpenFormAsync()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<TextBox>().Single(candidate => candidate.PlaceholderText == "00.000.000/0000-00");
        box.Focus();
        return (window, box);
    }

    [AvaloniaTheory]
    [InlineData("11222333000181", "11.222.333/0001-81")]
    [InlineData("12abc34501de35", "12.ABC.345/01DE-35")]
    [InlineData("11.222.333/0001-81", "11.222.333/0001-81")]
    [InlineData("11!22", "11.22")]
    [InlineData("11x22", "11.X22")]
    public async Task CnpjField_AppliesMaskWhileTyping(string typed, string expected)
    {
        var (window, box) = await OpenFormAsync();

        window.KeyTextInput(typed);
        Dispatcher.UIThread.RunJobs();

        box.Text.Should().Be(expected);
        _context.Companies.Form!.CnpjText.Should().Be(expected);
        box.CaretIndex.Should().Be(expected.Length);
    }

    [AvaloniaFact]
    public async Task CnpjField_AppliesMaskToPastedAndProgrammaticText()
    {
        var (_, box) = await OpenFormAsync();

        box.Text = "  11222333000181\n";
        Dispatcher.UIThread.RunJobs();

        box.Text.Should().Be("11.222.333/0001-81");
        _context.Companies.Form!.CnpjText.Should().Be("11.222.333/0001-81");
    }

    [AvaloniaFact]
    public async Task CnpjField_ShowsEditedCompanyAlreadyMasked()
    {
        var company = await _context.AddCompanyAsync("11222333000181", "Padaria");
        var window = await ShowWindowAsync();
        await _context.Companies.ActivateAsync();
        _context.Companies.Rows.Single().EditCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var box = window.GetVisualDescendants().OfType<TextBox>().Single(candidate => candidate.PlaceholderText == "00.000.000/0000-00");

        box.Text.Should().Be("11.222.333/0001-81");
        company.Cnpj.Should().Be("11222333000181");
    }

    [AvaloniaFact]
    public async Task CnpjField_BackspaceOverSeparatorKeepsDigits()
    {
        var (window, box) = await OpenFormAsync();
        window.KeyTextInput("112223");
        Dispatcher.UIThread.RunJobs();
        box.Text.Should().Be("11.222.3");

        box.CaretIndex = 3;
        window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        box.Text.Should().Be("11.222.3");
        box.CaretIndex.Should().Be(2);
    }

    [AvaloniaFact]
    public async Task CnpjField_TypingInTheMiddleKeepsTheCaretInPlace()
    {
        var (window, box) = await OpenFormAsync();
        window.KeyTextInput("11222333");
        Dispatcher.UIThread.RunJobs();
        box.CaretIndex = 3;

        window.KeyTextInput("9");
        Dispatcher.UIThread.RunJobs();

        box.Text.Should().Be("11.922.233/3");
        box.CaretIndex.Should().Be(4);
    }

    [AvaloniaFact]
    public async Task MoneyAndPercentFields_FilterLettersAndFormatOnLeave()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.SelectedRegime = RegimeOption.Find(ContabilDesk.Core.Entities.TaxRegime.SimplesNacional);
        Dispatcher.UIThread.RunJobs();
        var money = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsEffectivelyVisible && box.PlaceholderText == "0,00");
        money.Focus();

        window.KeyTextInput("R$ 1234,5abc");
        Dispatcher.UIThread.RunJobs();

        money.Text.Should().Be("1234,5");

        window.GetVisualDescendants().OfType<TextBox>().Single(box => box.PlaceholderText == "00.000.000/0000-00").Focus();
        Dispatcher.UIThread.RunJobs();

        money.Text.Should().Be("1.234,50");
        _context.Companies.Form.Rbt12Text.Should().Be("1.234,50");
    }

    [AvaloniaFact]
    public async Task MoneyField_DoesNotSilentlyDropTheDotOfAmbiguousInput()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.SelectedRegime = RegimeOption.Find(ContabilDesk.Core.Entities.TaxRegime.SimplesNacional);
        Dispatcher.UIThread.RunJobs();
        var money = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsEffectivelyVisible && box.PlaceholderText == "0,00");
        money.Focus();

        window.KeyTextInput("1234.56");
        window.GetVisualDescendants().OfType<TextBox>().Single(box => box.PlaceholderText == "00.000.000/0000-00").Focus();
        Dispatcher.UIThread.RunJobs();

        money.Text.Should().Be("1234.56");
    }

    [AvaloniaFact]
    public async Task CompanyForm_BackButtonIsAtTheTopAndSaveIsTheOnlyButtonAtTheBottom()
    {
        var (window, _) = await OpenFormAsync();

        var buttons = window.GetVisualDescendants().OfType<IconButton>().Where(button => button.IsEffectivelyVisible).ToList();
        var back = buttons.Single(button => Equals(button.Content, "Voltar para Empresas"));
        var save = buttons.Single(button => Equals(button.Content, "Salvar"));

        Avalonia.VisualExtensions.TranslatePoint(back, new Avalonia.Point(0, 0), window)!.Value.Y.Should().BeLessThan(Avalonia.VisualExtensions.TranslatePoint(save, new Avalonia.Point(0, 0), window)!.Value.Y);
        back.IsCancel.Should().BeTrue();
        save.IsDefault.Should().BeTrue();
        buttons.Select(button => button.Content).Should().NotContain("Cancelar");
    }

    [AvaloniaFact]
    public async Task CompanyList_PutsActionsFirstAndKeepsThemFrozen()
    {
        await _context.AddCompanyAsync();
        var window = await ShowWindowAsync();
        await _context.Companies.ActivateAsync();
        Dispatcher.UIThread.RunJobs();

        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single();

        grid.Columns[0].Header.Should().Be("Ações");
        grid.Columns.Skip(1).Select(column => column.Header).Should().Equal("Razão social", "CNPJ", "Regime", "Situação");
        grid.FrozenColumnCount.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task CompanyList_ActionsAreIconOnlyButtonsWithTooltipAndAccessibleName()
    {
        await _context.AddCompanyAsync();
        var window = await ShowWindowAsync();
        await _context.Companies.ActivateAsync();
        Dispatcher.UIThread.RunJobs();

        var buttons = window.GetVisualDescendants().OfType<DataGrid>().Single().GetVisualDescendants().OfType<IconOnlyButton>().Where(button => button.IsEffectivelyVisible).ToList();

        buttons.Select(button => button.Label).Should().Equal("Editar empresa", "Abrir a competência", "Inativar empresa");
        buttons.Should().OnlyContain(button => button.Content is FluentAvalonia.UI.Controls.FASymbolIcon);
        buttons.Select(button => ((FluentAvalonia.UI.Controls.FASymbolIcon)button.Content!).Symbol).Should()
            .Equal(FluentAvalonia.UI.Controls.FASymbol.Edit, FluentAvalonia.UI.Controls.FASymbol.Calendar, FluentAvalonia.UI.Controls.FASymbol.BlockContact);
        window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Text).Should().NotContain(["Editar", "Inativar", "Reativar"]);
        buttons.Should().OnlyContain(button => Equals(ToolTip.GetTip(button), button.Label));
        buttons.Should().OnlyContain(button => AutomationProperties.GetName(button) == button.Label);
        window.GetVisualDescendants().OfType<DataGrid>().Single().GetVisualDescendants().OfType<IconButton>().Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task CompanyList_InactiveRowShowsReactivateInsteadOfDeactivate()
    {
        await _context.AddCompanyAsync(isActive: false);
        _context.Companies.ShowInactive = true;
        var window = await ShowWindowAsync();
        await _context.Companies.ActivateAsync();
        Dispatcher.UIThread.RunJobs();

        window.GetVisualDescendants().OfType<DataGrid>().Single().GetVisualDescendants().OfType<IconOnlyButton>().Where(button => button.IsEffectivelyVisible)
            .Select(button => button.Label).Should().Equal("Editar empresa", "Reativar empresa");
    }

    [AvaloniaFact]
    public async Task CompanyForm_EscapeWithChangesOpensTheDiscardQuestionAndKeepsTheForm()
    {
        var (window, box) = await OpenFormAsync();
        window.KeyTextInput("11");
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        _context.Dialogs.Confirmations.Should().ContainSingle().Which.Title.Should().Be("Descartar as alterações?");
        _context.Companies.IsEditing.Should().BeTrue();
        box.Text.Should().Be("11");
        window.GetVisualDescendants().OfType<Notice>().Where(notice => notice.IsEffectivelyVisible && notice.Kind == NoticeKind.Error).Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task CompanyForm_EscapeWithoutChangesLeavesWithoutAsking()
    {
        var (window, _) = await OpenFormAsync();

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        _context.Dialogs.Confirmations.Should().BeEmpty();
        _context.Companies.IsListing.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task CompanyForm_IsCenteredOnWideWindowsAndFillsNarrowOnes()
    {
        var window = await ShowWindowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        window.Width = 1900;
        Dispatcher.UIThread.RunJobs();

        var header = window.GetVisualDescendants().OfType<IconButton>().Single(button => button.IsEffectivelyVisible && Equals(button.Content, "Voltar para Empresas"));
        var save = window.GetVisualDescendants().OfType<IconButton>().Single(button => button.IsEffectivelyVisible && Equals(button.Content, "Salvar"));
        var cnpj = window.GetVisualDescendants().OfType<TextBox>().First(box => box.IsEffectivelyVisible);
        var contentLeft = 260.0;
        var contentWidth = window.Bounds.Width - contentLeft;
        var left = Avalonia.VisualExtensions.TranslatePoint(save, new Avalonia.Point(0, 0), window)!.Value.X;
        var fieldRight = Avalonia.VisualExtensions.TranslatePoint(cnpj, new Avalonia.Point(0, 0), window)!.Value.X + cnpj.Bounds.Width;

        left.Should().BeGreaterThan(contentLeft + contentWidth * 0.25);
        (window.Bounds.Width - fieldRight).Should().BeGreaterThan(contentWidth * 0.2);
        header.Bounds.Width.Should().BeGreaterThan(0);

        window.Width = 860;
        Dispatcher.UIThread.RunJobs();

        Avalonia.VisualExtensions.TranslatePoint(save, new Avalonia.Point(0, 0), window)!.Value.X.Should().BeLessThan(contentLeft + 80);
    }
}
