using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Settings;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public class SettingsViewModelTests
{
    private readonly TestContext _context = new();

    private SettingsViewModel Settings => _context.Preferences;

    private async Task ActivateAsync() => await Settings.ActivateAsync();

    private string? LastNotification => _context.NotificationRepository.Stored.LastOrDefault()?.Title;

    [Fact]
    public async Task Activate_SeedsAndShowsAccountsRulesAndPostingAccounts()
    {
        await ActivateAsync();

        Settings.Accounts.Should().HaveCount(5);
        Settings.Rules.Should().HaveCount(3);
        Settings.SelectedBank!.Code.Should().Be(FakeAccountingTablesProvider.Bank);
        Settings.SelectedSuppliers!.Code.Should().Be(FakeAccountingTablesProvider.Suppliers);
        Settings.HasPostingChanges.Should().BeFalse();
        Settings.IsCnpjLookupEnabled.Should().BeTrue();
        Settings.OutputFolder.Should().Be("/saidas");
        Settings.DataFolder.Should().Be("/dados");
    }

    [Fact]
    public async Task Activate_WithBrokenDefaultFilesExplainsAndKeepsTheScreenUsable()
    {
        _context.AccountingFiles.FailWith = new AccountingTablesException("chart-of-accounts.json: arquivo inválido.");

        await ActivateAsync();

        _context.Dialogs.Errors.Should().ContainSingle().Which.Title.Should().Be("Parâmetros iniciais inválidos");
        Settings.ShowNoAccountsNotice.Should().BeTrue();
        Settings.ShowNoRulesNotice.Should().BeTrue();
    }

    [Fact]
    public async Task Activate_ShowsAModalWhenTheDatabaseFails()
    {
        _context.LedgerRepository.FailWith = new InvalidOperationException("banco");

        await ActivateAsync();

        _context.Dialogs.Errors.Should().ContainSingle().Which.Title.Should().Be("Algo deu errado");
    }

    [Fact]
    public async Task LookupSwitch_IsStoredAndReachesTheCompanyForm()
    {
        await ActivateAsync();

        Settings.IsCnpjLookupEnabled = false;
        await _context.Companies.ActivateAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        var form = _context.Companies.Form!;
        form.CnpjText = "11222333000181";

        _context.Settings.Values[SettingKeys.CnpjLookup].Should().Be("false");
        form.IsLookupEnabled.Should().BeFalse();
        form.LookupCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task ChooseOutputFolder_StoresTheChoiceAndIgnoresCancel()
    {
        await ActivateAsync();

        await Settings.ChooseOutputFolderCommand.ExecuteAsync(null);
        var afterCancel = Settings.OutputFolder;
        _context.FilePicker.FolderAnswer = "/tmp/planilhas";
        await Settings.ChooseOutputFolderCommand.ExecuteAsync(null);

        afterCancel.Should().Be("/saidas");
        Settings.OutputFolder.Should().Be("/tmp/planilhas");
        _context.Settings.Values[SettingKeys.OutputFolder].Should().Be("/tmp/planilhas");
    }

    [Fact]
    public async Task RestoreOutputFolder_OnlyOffersItForACustomFolderAndForgetsTheChoice()
    {
        await ActivateAsync();
        var offeredWithDefault = Settings.HasCustomOutputFolder;
        _context.FilePicker.FolderAnswer = "/tmp/planilhas";
        await Settings.ChooseOutputFolderCommand.ExecuteAsync(null);
        var offeredWithCustom = Settings.HasCustomOutputFolder;

        await Settings.RestoreOutputFolderCommand.ExecuteAsync(null);

        offeredWithDefault.Should().BeFalse();
        offeredWithCustom.Should().BeTrue();
        Settings.OutputFolder.Should().Be("/saidas");
        Settings.HasCustomOutputFolder.Should().BeFalse();
        _context.Settings.Values.Should().NotContainKey(SettingKeys.OutputFolder);
    }

    [Fact]
    public async Task Save_InvalidAccountKeepsTheFormOpenWithFieldErrors()
    {
        await ActivateAsync();
        Settings.NewAccountCommand.Execute(null);

        await Settings.SaveCommand.ExecuteAsync(null);

        var form = Settings.Form.Should().BeOfType<AccountFormViewModel>().Subject;
        form.CodeError.Should().NotBeNull();
        form.NameError.Should().NotBeNull();
    }

    [Fact]
    public async Task Save_NewAccountClosesPublishesAndListsIt()
    {
        await ActivateAsync();
        Settings.NewAccountCommand.Execute(null);
        var form = (AccountFormViewModel)Settings.Form!;
        form.Code = "9.9";
        form.Name = "Condomínio";

        await Settings.SaveCommand.ExecuteAsync(null);

        Settings.Form.Should().BeNull();
        Settings.Accounts.Should().Contain(row => row.Code == "9.9");
        Settings.AccountOptions.Should().Contain(option => option.Code == "9.9");
        LastNotification.Should().Be("Conta cadastrada");
    }

    [Fact]
    public async Task EditAccount_LocksTheCodeOnlyWhenTheAccountIsInUse()
    {
        await ActivateAsync();
        Settings.NewAccountCommand.Execute(null);
        var created = (AccountFormViewModel)Settings.Form!;
        created.Code = "9.9";
        created.Name = "Condomínio";
        await Settings.SaveCommand.ExecuteAsync(null);

        await Settings.Accounts.Single(row => row.Code == FakeAccountingTablesProvider.Rent).EditCommand.ExecuteAsync(null);
        var used = (AccountFormViewModel)Settings.Form!;
        await Settings.BackCommand.ExecuteAsync(null);
        await Settings.Accounts.Single(row => row.Code == "9.9").EditCommand.ExecuteAsync(null);
        var unused = (AccountFormViewModel)Settings.Form!;
        unused.Code = "9.8";
        await Settings.SaveCommand.ExecuteAsync(null);

        used.IsCodeLocked.Should().BeTrue();
        unused.IsCodeLocked.Should().BeFalse();
        Settings.Accounts.Select(row => row.Code).Should().Contain("9.8").And.NotContain("9.9");
    }

    [Fact]
    public async Task Save_NewRuleUsesTheChosenAccount()
    {
        await ActivateAsync();
        Settings.NewRuleCommand.Execute(null);
        var form = (RuleFormViewModel)Settings.Form!;
        form.Keyword = "CONDOMINIO";
        form.SelectedAccount = form.AccountOptions.Single(option => option.Code == FakeAccountingTablesProvider.Rent);

        await Settings.SaveCommand.ExecuteAsync(null);

        Settings.Rules.Should().Contain(row => row.Keyword == "CONDOMINIO" && row.DirectionText == "Débito" && row.AccountText.EndsWith("Aluguel"));
        LastNotification.Should().Be("Regra cadastrada");
    }

    [Fact]
    public async Task Save_DatabaseFailureKeepsTheFormAndShowsAModal()
    {
        await ActivateAsync();
        Settings.NewAccountCommand.Execute(null);
        _context.LedgerRepository.FailWith = new InvalidOperationException("banco");

        await Settings.SaveCommand.ExecuteAsync(null);

        Settings.Form.Should().NotBeNull();
        _context.Dialogs.Errors.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Back_AsksOnlyWhenTheFormChanged(bool isUntouched, bool isAsked)
    {
        await ActivateAsync();
        Settings.NewRuleCommand.Execute(null);

        if (!isUntouched)
        {
            ((RuleFormViewModel)Settings.Form!).Keyword = "X";
        }

        _context.Dialogs.ConfirmAnswer = false;
        await Settings.BackCommand.ExecuteAsync(null);

        _context.Dialogs.Confirmations.Count.Should().Be(isAsked ? 1 : 0);
        (Settings.Form is null).Should().Be(!isAsked);
    }

    [Fact]
    public async Task ToggleAccountInUse_WarnsAndKeepsItActive()
    {
        await ActivateAsync();

        await Settings.Accounts.Single(row => row.Code == FakeAccountingTablesProvider.Bank).ToggleActiveCommand.ExecuteAsync(null);

        LastNotification.Should().Be("Conta não inativada");
        _context.NotificationRepository.Stored[^1].Kind.Should().Be(NotificationKind.Warning);
        Settings.Accounts.Should().HaveCount(5);
    }

    [Fact]
    public async Task ToggleRule_ShowsItInTheInactiveList()
    {
        await ActivateAsync();

        await Settings.Rules.Single(row => row.Keyword == "ALUGUEL").ToggleActiveCommand.ExecuteAsync(null);
        var active = Settings.Rules.Select(row => row.Keyword).ToList();
        Settings.ShowInactiveRules = true;

        active.Should().NotContain("ALUGUEL");
        Settings.Rules.Should().ContainSingle().Which.Keyword.Should().Be("ALUGUEL");
    }

    [Fact]
    public async Task SavePosting_StoresTheSelectionAndPublishes()
    {
        await ActivateAsync();
        Settings.SelectedBank = Settings.AccountOptions.Single(option => option.Code == FakeAccountingTablesProvider.Rent);

        await Settings.SavePostingCommand.ExecuteAsync(null);

        _context.LedgerRepository.Posting.Bank.Should().Be(FakeAccountingTablesProvider.Rent);
        Settings.HasPostingChanges.Should().BeFalse();
        LastNotification.Should().Be("Contas dos lançamentos atualizadas");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Leaving_WithUnsavedPostingAccountsAsks(bool discards, bool leaves)
    {
        await ActivateAsync();
        Settings.SelectedBank = Settings.AccountOptions.Single(option => option.Code == FakeAccountingTablesProvider.Rent);
        _context.Dialogs.ConfirmAnswer = discards;

        (await Settings.ConfirmLeaveAsync()).Should().Be(leaves);
        _context.Dialogs.Confirmations.Should().ContainSingle();
    }

    [Fact]
    public async Task UnsavedPostingAccounts_SurviveSavingAnotherItem()
    {
        await ActivateAsync();
        Settings.SelectedBank = Settings.AccountOptions.Single(option => option.Code == FakeAccountingTablesProvider.Rent);
        Settings.NewAccountCommand.Execute(null);
        var form = (AccountFormViewModel)Settings.Form!;
        form.Code = "9.9";
        form.Name = "Condomínio";

        await Settings.SaveCommand.ExecuteAsync(null);

        Settings.SelectedBank!.Code.Should().Be(FakeAccountingTablesProvider.Rent);
        Settings.HasPostingChanges.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Import_AsksBeforeApplying(bool confirms, int added)
    {
        await ActivateAsync();
        _context.FilePicker.ParametersAnswer = ["contas.json"];
        _context.AccountingFiles.Import = new AccountingImport([new Account("9.9", "Condomínio")], null, null, null, []);
        _context.Dialogs.ConfirmAnswer = confirms;

        await Settings.ImportCommand.ExecuteAsync(null);

        _context.LedgerRepository.StoredAccounts.Count(account => account.Code == "9.9").Should().Be(added);
    }

    [Fact]
    public async Task Import_InvalidFileShowsTheReasonInAModal()
    {
        await ActivateAsync();
        _context.FilePicker.ParametersAnswer = ["errado.json"];
        _context.AccountingFiles.FailWith = new AccountingTablesException("errado.json: arquivo inválido.");
        _context.Dialogs.ConfirmAnswer = true;

        await Settings.ImportCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle().Which.Title.Should().Be("Arquivo de parâmetros inválido");
    }
}
