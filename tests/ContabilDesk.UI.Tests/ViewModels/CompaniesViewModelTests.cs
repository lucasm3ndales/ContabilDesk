using System.Globalization;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Registry;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.UI.Tests.ViewModels;

public class CompaniesViewModelTests
{
    private const string ValidCnpj = "11.222.333/0001-81";
    private const string OtherValidCnpj = "12.ABC.345/01DE-35";

    private readonly FakeCompanyRepository _repository = new();
    private readonly FakeCnpjLookup _lookup = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeNotificationRepository _notificationRepository = new();
    private readonly CompaniesViewModel _viewModel;

    public CompaniesViewModelTests()
    {
        var culture = new CultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;

        _viewModel = new CompaniesViewModel(new CompanyService(_repository), _lookup, new FakeSettingStore(), _dialogs, new NotificationService(_notificationRepository, new FixedTimeProvider(TestContext.Now)), new LedgerService(new FakeLedgerRepository(), new FakeAccountingFiles()));
    }

    private async Task FillAndSaveAsync(string cnpj, string name, TaxRegime regime, string rbt12 = "", string rate = "")
    {
        _viewModel.NewCompanyCommand.Execute(null);
        var form = _viewModel.Form!;
        form.CnpjText = cnpj;
        form.LegalName = name;
        form.SelectedRegime = RegimeOption.Find(regime);
        form.Rbt12Text = rbt12;
        form.PresumedProfitRateText = rate;
        await _viewModel.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Activate_ShowsNoCompaniesNoticeWhenNoCompanies()
    {
        await _viewModel.ActivateAsync();

        _viewModel.IsEmpty.Should().BeTrue();
        _viewModel.HasRows.Should().BeFalse();
        _viewModel.ShowNoCompaniesNotice.Should().BeTrue();
        _viewModel.ShowNoResultsNotice.Should().BeFalse();
    }

    [Fact]
    public void NewCompany_OpensEmptyFormWithoutRegime()
    {
        _viewModel.NewCompanyCommand.Execute(null);

        _viewModel.IsEditing.Should().BeTrue();
        _viewModel.IsListing.Should().BeFalse();
        _viewModel.Form!.IsNew.Should().BeTrue();
        _viewModel.Form.Title.Should().Be("Nova empresa");
        _viewModel.Form.SelectedRegime.Should().BeNull();
    }

    [Fact]
    public async Task Save_WithEmptyFormShowsRequiredErrorsAndKeepsEditing()
    {
        _viewModel.NewCompanyCommand.Execute(null);

        await _viewModel.SaveCommand.ExecuteAsync(null);

        var form = _viewModel.Form!;
        _viewModel.IsEditing.Should().BeTrue();
        form.CnpjError.Should().NotBeNullOrEmpty();
        form.LegalNameError.Should().NotBeNullOrEmpty();
        form.RegimeError.Should().NotBeNullOrEmpty();
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_StoresCompanyAndReturnsToList()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria Pão Quente", TaxRegime.SimplesNacional, rbt12: "1.234.567,89");

        _viewModel.IsListing.Should().BeTrue();
        _viewModel.Rows.Should().ContainSingle();
        var row = _viewModel.Rows[0];
        row.CnpjText.Should().Be(ValidCnpj);
        row.Regime.Should().Be("Simples Nacional");
        row.Situation.Should().Be("Ativa");
        _repository.Stored.Single().Rbt12.Should().Be(1234567.89m);
    }

    [Fact]
    public async Task Save_ShowsDuplicatedCnpjError()
    {
        await FillAndSaveAsync(ValidCnpj, "Primeira", TaxRegime.LucroReal);

        await FillAndSaveAsync(ValidCnpj, "Segunda", TaxRegime.LucroReal);

        _viewModel.IsEditing.Should().BeTrue();
        _viewModel.Form!.CnpjError.Should().Contain("Já existe");
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Save_ReportsInvalidNumberTogetherWithOtherErrors()
    {
        await FillAndSaveAsync("123", "", TaxRegime.SimplesNacional, rbt12: "abc");

        var form = _viewModel.Form!;
        form.Rbt12Error.Should().Contain("inválido");
        form.CnpjError.Should().NotBeNullOrEmpty();
        form.LegalNameError.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Save_ValidatesPresumedProfitRateRange()
    {
        await FillAndSaveAsync(ValidCnpj, "Serviços", TaxRegime.LucroPresumido, rate: "150");

        _viewModel.Form!.PresumedProfitRateError.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Save_IgnoresFieldsOfOtherRegime()
    {
        await FillAndSaveAsync(ValidCnpj, "Indústria", TaxRegime.LucroReal, rbt12: "texto inválido", rate: "xx");

        _viewModel.IsListing.Should().BeTrue();
        var stored = _repository.Stored.Single();
        stored.Rbt12.Should().BeNull();
        stored.PresumedProfitRate.Should().BeNull();
    }

    [Fact]
    public async Task EditingField_ClearsItsError()
    {
        _viewModel.NewCompanyCommand.Execute(null);
        await _viewModel.SaveCommand.ExecuteAsync(null);
        var form = _viewModel.Form!;

        form.LegalName = "Padaria";

        form.LegalNameError.Should().BeNull();
        form.CnpjError.Should().NotBeNull();
    }

    [Fact]
    public void RegimeChoice_TogglesRegimeFields()
    {
        _viewModel.NewCompanyCommand.Execute(null);
        var form = _viewModel.Form!;

        form.SelectedRegime = RegimeOption.Find(TaxRegime.SimplesNacional);
        form.IsSimplesNacional.Should().BeTrue();
        form.IsLucroPresumido.Should().BeFalse();

        form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroPresumido);
        form.IsSimplesNacional.Should().BeFalse();
        form.IsLucroPresumido.Should().BeTrue();
    }

    [Fact]
    public async Task Edit_LoadsFormattedValuesAndSavesChanges()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: "1.000,50");

        _viewModel.Rows[0].EditCommand.Execute(null);
        var form = _viewModel.Form!;

        form.IsNew.Should().BeFalse();
        form.Title.Should().Be("Editar empresa");
        form.CnpjText.Should().Be(ValidCnpj);
        form.Rbt12Text.Should().Be("1.000,50");

        form.LegalName = "Padaria Nova";
        await _viewModel.SaveCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        _repository.Stored.Single().LegalName.Should().Be("Padaria Nova");
    }

    [Fact]
    public async Task ToggleActive_MovesCompanyBetweenActiveAndInactiveLists()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);

        await _viewModel.Rows[0].ToggleActiveCommand.ExecuteAsync(null);

        _viewModel.Rows.Should().BeEmpty();

        _viewModel.ShowInactive = true;
        await _viewModel.RefreshAsync();

        var row = _viewModel.Rows.Should().ContainSingle().Subject;
        row.Situation.Should().Be("Inativa");

        await row.ToggleActiveCommand.ExecuteAsync(null);

        _viewModel.Rows.Should().BeEmpty();
        _viewModel.ShowNoResultsNotice.Should().BeTrue();

        _viewModel.ShowInactive = false;
        await _viewModel.RefreshAsync();

        _viewModel.Rows.Should().ContainSingle().Which.Situation.Should().Be("Ativa");
    }

    [Fact]
    public async Task Search_FiltersRowsAndSwitchesToNoResultsNotice()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        await FillAndSaveAsync(OtherValidCnpj, "Metalúrgica", TaxRegime.LucroPresumido);

        _viewModel.Table.SearchText = "metal";
        await _viewModel.RefreshAsync();
        _viewModel.Rows.Should().ContainSingle().Which.LegalName.Should().Be("Metalúrgica");

        _viewModel.Table.SearchText = "nada";
        await _viewModel.RefreshAsync();
        _viewModel.IsEmpty.Should().BeTrue();
        _viewModel.ShowNoResultsNotice.Should().BeTrue();
        _viewModel.ShowNoCompaniesNotice.Should().BeFalse();
    }

    [Fact]
    public async Task RegimeFilter_RestrictsRows()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        await FillAndSaveAsync(OtherValidCnpj, "Metalúrgica", TaxRegime.LucroPresumido);

        _viewModel.SelectedRegimeFilter = RegimeOption.Find(TaxRegime.LucroPresumido);
        await _viewModel.RefreshAsync();

        _viewModel.Rows.Should().ContainSingle().Which.LegalName.Should().Be("Metalúrgica");
    }

    [Theory]
    [InlineData("1234.56")]
    [InlineData("12.34.56")]
    [InlineData("1,234,56")]
    [InlineData("-5")]
    [InlineData("R$ 10")]
    public async Task Save_RejectsAmbiguousOrMalformedMoney(string rbt12)
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: rbt12);

        _viewModel.Form!.Rbt12Error.Should().NotBeNullOrEmpty();
        _repository.Stored.Should().BeEmpty();
    }

    [Theory]
    [InlineData("7.5")]
    [InlineData("1.000")]
    [InlineData("7,5%")]
    public async Task Save_RejectsAmbiguousOrMalformedRate(string rate)
    {
        await FillAndSaveAsync(ValidCnpj, "Serviços", TaxRegime.LucroPresumido, rate: rate);

        _viewModel.Form!.PresumedProfitRateError.Should().NotBeNullOrEmpty();
        _repository.Stored.Should().BeEmpty();
    }

    [Theory]
    [InlineData("1234,56", 1234.56)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1234", 1234)]
    [InlineData(" 0,5 ", 0.5)]
    public async Task Save_AcceptsBrazilianMoneyFormats(string rbt12, double expected)
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: rbt12);

        _repository.Stored.Single().Rbt12.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData("7,5", 7.5)]
    [InlineData("32", 32)]
    [InlineData("0,25", 0.25)]
    public async Task Save_AcceptsBrazilianRateFormats(string rate, double expected)
    {
        await FillAndSaveAsync(ValidCnpj, "Serviços", TaxRegime.LucroPresumido, rate: rate);

        _repository.Stored.Single().PresumedProfitRate.Should().Be((decimal)expected);
    }

    [Fact]
    public async Task Save_RejectsMoreThanTwoDecimals()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: "1,239");

        _viewModel.Form!.Rbt12Error.Should().Contain("duas casas");
    }

    [Fact]
    public async Task Save_RejectsAbsurdlyLargeMoney()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: "99999999999999999999");

        _viewModel.Form!.Rbt12Error.Should().NotBeNullOrEmpty();
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_DuplicatedCnpjOfInactiveCompanyExplainsHowToReactivate()
    {
        await FillAndSaveAsync(ValidCnpj, "Primeira", TaxRegime.LucroReal);
        await _viewModel.Rows[0].ToggleActiveCommand.ExecuteAsync(null);

        await FillAndSaveAsync(ValidCnpj, "Segunda", TaxRegime.LucroReal);

        _viewModel.Form!.CnpjError.Should().Contain("inativa").And.Contain("Mostrar inativas");
    }

    [Fact]
    public void Notices_AreHiddenUntilFirstLoadFinishes()
    {
        _viewModel.ShowNoCompaniesNotice.Should().BeFalse();
        _viewModel.ShowNoResultsNotice.Should().BeFalse();
    }

    [Fact]
    public async Task NewForm_UsesLookupResultAndStillSavesNormally()
    {
        _lookup.Result = CnpjLookupResult.Found(new CnpjRegistration(
            "PADARIA PAO QUENTE LTDA", true, "ATIVA", true, false, [], "BrasilAPI"));
        await _viewModel.ActivateAsync();
        _viewModel.NewCompanyCommand.Execute(null);
        _viewModel.Form!.CnpjText = ValidCnpj;

        await _viewModel.Form.LookupCommand.ExecuteAsync(null);
        await _viewModel.SaveCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        var stored = _repository.Stored.Single();
        stored.LegalName.Should().Be("PADARIA PAO QUENTE LTDA");
        stored.TaxRegime.Should().Be(TaxRegime.SimplesNacional);
    }

    [Fact]
    public async Task Edit_FormUsesTheSameLookup()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        _viewModel.Rows[0].EditCommand.Execute(null);
        _lookup.Result = CnpjLookupResult.NotFound();

        await _viewModel.Form!.LookupCommand.ExecuteAsync(null);

        _lookup.Calls.Should().ContainSingle();
        _viewModel.Form.LookupTitle.Should().Contain("não encontrado");
    }

    [Fact]
    public async Task Edit_IsNotDirtyUntilSomethingChangesAndCleanAgainWhenReverted()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: "1.000,50");
        _viewModel.Rows[0].EditCommand.Execute(null);
        var form = _viewModel.Form!;

        form.IsDirty.Should().BeFalse();
        
        form.LegalName = "Padaria Nova";
        form.IsDirty.Should().BeTrue();
        
        form.LegalName = "Padaria";
        form.IsDirty.Should().BeFalse();
    }

    [Theory]
    [InlineData("cnpj")]
    [InlineData("name")]
    [InlineData("regime")]
    [InlineData("annex")]
    [InlineData("rbt12")]
    [InlineData("active")]
    public async Task Form_EveryFieldCountsAsAChange(string field)
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.SimplesNacional, rbt12: "1.000,50");
        _viewModel.Rows[0].EditCommand.Execute(null);
        var form = _viewModel.Form!;

        switch (field)
        {
            case "cnpj": form.CnpjText = OtherValidCnpj; break;
            case "name": form.LegalName = "Outro"; break;
            case "regime": form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroReal); break;
            case "annex": form.SelectedAnnex = AnnexOption.Find(SimplesAnnex.III); break;
            case "rbt12": form.Rbt12Text = "2.000,00"; break;
            case "active": form.IsActive = false; break;
        }

        form.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task PresumedRateChangeCountsAsAChange()
    {
        await FillAndSaveAsync(ValidCnpj, "Serviços", TaxRegime.LucroPresumido, rate: "32");
        _viewModel.Rows[0].EditCommand.Execute(null);

        _viewModel.Form!.PresumedProfitRateText = "8";

        _viewModel.Form.IsDirty.Should().BeTrue();
    }

    [Fact]
    public void Form_WhitespaceOnlyDoesNotCountAsAChange()
    {
        _viewModel.NewCompanyCommand.Execute(null);

        _viewModel.Form!.LegalName = "   ";

        _viewModel.Form.IsDirty.Should().BeFalse();
    }


    [Fact]
    public async Task Back_DiscardsChangesWithoutSavingWhenUserConfirms()
    {
        _dialogs.ConfirmAnswer = true;
        _viewModel.NewCompanyCommand.Execute(null);
        _viewModel.Form!.LegalName = "Não salvar";

        await _viewModel.BackCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        _dialogs.Confirmations.Should().ContainSingle().Which.Should().Be((
            "Descartar as alterações?",
            "Você alterou dados desta empresa que ainda não foram salvos. Se continuar, essas alterações serão perdidas.",
            "Descartar",
            "Continuar editando"));
        await _viewModel.RefreshAsync();
        _viewModel.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Back_KeepsTheFormAndEverythingTypedWhenUserDeclines()
    {
        _dialogs.ConfirmAnswer = false;
        _viewModel.NewCompanyCommand.Execute(null);
        var form = _viewModel.Form!;
        form.LegalName = "Rascunho";

        await _viewModel.BackCommand.ExecuteAsync(null);

        _viewModel.IsEditing.Should().BeTrue();
        _viewModel.Form.Should().BeSameAs(form);
        form.LegalName.Should().Be("Rascunho");
        _dialogs.Confirmations.Should().ContainSingle();
    }

    [Fact]
    public async Task Back_LeavesWithoutAskingWhenNothingWasChanged()
    {
        _viewModel.NewCompanyCommand.Execute(null);

        await _viewModel.BackCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        _dialogs.Confirmations.Should().BeEmpty();
    }

    [Fact]
    public async Task Back_DoesNothingWhenThereIsNoForm()
    {
        await _viewModel.BackCommand.ExecuteAsync(null);

        _dialogs.Confirmations.Should().BeEmpty();
        _viewModel.IsListing.Should().BeTrue();
    }

    [Fact]
    public async Task Back_WithUnchangedEditClosesWithoutAsking()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        _viewModel.Rows[0].EditCommand.Execute(null);

        await _viewModel.BackCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        _dialogs.Confirmations.Should().BeEmpty();
    }

    [Fact]
    public async Task Back_WhileTheQuestionIsOpenDoesNotAskTwice()
    {
        _dialogs.Gate = new TaskCompletionSource<bool>();
        _viewModel.NewCompanyCommand.Execute(null);
        _viewModel.Form!.LegalName = "Rascunho";

        var first = _viewModel.ConfirmLeaveAsync();
        var second = await _viewModel.ConfirmLeaveAsync();
        _dialogs.Gate.SetResult(true);

        second.Should().BeFalse();
        (await first).Should().BeTrue();
        _dialogs.Confirmations.Should().ContainSingle();
    }

    [Fact]
    public async Task Save_ClosesWithoutAskingAnything()
    {
        _viewModel.NewCompanyCommand.Execute(null);
        var form = _viewModel.Form!;
        form.CnpjText = ValidCnpj;
        form.LegalName = "Padaria";
        form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroReal);

        await _viewModel.SaveCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        _dialogs.Confirmations.Should().BeEmpty();
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Activate_ShowsLoadFailureInAModalAndRecoversOnNextRefresh()
    {
        _repository.FailWith = new IOException("disco indisponível");

        await _viewModel.ActivateAsync();

        _dialogs.Errors.Should().ContainSingle().Which.Message.Should().Contain("carregar");
        _dialogs.Errors[0].Title.Should().Be("Algo deu errado");
        _viewModel.ShowNoCompaniesNotice.Should().BeFalse();

        _repository.FailWith = null;
        await _viewModel.RefreshAsync();

        _dialogs.Errors.Should().ContainSingle();
        _viewModel.ShowNoCompaniesNotice.Should().BeTrue();
    }

    [Fact]
    public async Task Save_KeepsFormOpenAndShowsFailureInAModal()
    {
        await _viewModel.ActivateAsync();
        _viewModel.NewCompanyCommand.Execute(null);
        var form = _viewModel.Form!;
        form.CnpjText = ValidCnpj;
        form.LegalName = "Padaria";
        form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroReal);
        _repository.FailWith = new IOException("disco cheio");

        var action = () => _viewModel.SaveCommand.ExecuteAsync(null);

        await action.Should().NotThrowAsync();
        _viewModel.IsEditing.Should().BeTrue();
        _viewModel.Form.Should().BeSameAs(form);
        _dialogs.Errors.Should().ContainSingle().Which.Message.Should().Contain("salvar");

        _repository.FailWith = null;
        await _viewModel.SaveCommand.ExecuteAsync(null);

        _viewModel.IsListing.Should().BeTrue();
        _dialogs.Errors.Should().ContainSingle();
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task ToggleActive_ShowsFailureInAModalWithoutThrowing()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        _repository.FailWith = new IOException("bloqueado");

        var action = () => _viewModel.Rows[0].ToggleActiveCommand.ExecuteAsync(null);

        await action.Should().NotThrowAsync();
        _dialogs.Errors.Should().ContainSingle().Which.Message.Should().Contain("situação");
        _repository.Stored.Single().IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ValidationProblemsStayInTheFieldsAndDoNotOpenAModal()
    {
        _viewModel.NewCompanyCommand.Execute(null);
        _viewModel.Form!.CnpjText = "123";

        await _viewModel.SaveCommand.ExecuteAsync(null);

        _viewModel.Form.CnpjError.Should().NotBeNullOrEmpty();
        _dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_NewCompanyPublishesASuccessNotification()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria Pão Quente", TaxRegime.LucroReal);

        var stored = _notificationRepository.Stored.Should().ContainSingle().Subject;
        stored.Kind.Should().Be(NotificationKind.Success);
        stored.Title.Should().Be("Empresa cadastrada");
        stored.Message.Should().Be("Padaria Pão Quente · 11.222.333/0001-81");
    }

    [Fact]
    public async Task Save_EditingPublishesAnUpdateNotification()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        _viewModel.Rows[0].EditCommand.Execute(null);
        _viewModel.Form!.LegalName = "Padaria Nova";

        await _viewModel.SaveCommand.ExecuteAsync(null);

        _notificationRepository.Stored.Select(item => item.Title).Should().Equal("Empresa cadastrada", "Empresa atualizada");
        _notificationRepository.Stored[1].Message.Should().Be("Padaria Nova · 11.222.333/0001-81");
    }

    [Fact]
    public async Task Save_WithValidationErrorsPublishesNothing()
    {
        _viewModel.NewCompanyCommand.Execute(null);
        _viewModel.Form!.CnpjText = "123";

        await _viewModel.SaveCommand.ExecuteAsync(null);

        _notificationRepository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_StillClosesTheFormWhenTheHistoryCannotBeSaved()
    {
        _notificationRepository.FailWith = new IOException("disco cheio");

        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);

        _viewModel.IsListing.Should().BeTrue();
        _repository.Stored.Should().ContainSingle();
        _dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task ToggleActive_PublishesDeactivatedAndReactivated()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);

        await _viewModel.Rows[0].ToggleActiveCommand.ExecuteAsync(null);
        _viewModel.ShowInactive = true;
        await _viewModel.RefreshAsync();
        await _viewModel.Rows[0].ToggleActiveCommand.ExecuteAsync(null);

        _notificationRepository.Stored.Select(item => item.Title).Should().Equal("Empresa cadastrada", "Empresa inativada", "Empresa reativada");
        _notificationRepository.Stored[1].Message.Should().Be("Padaria · 11.222.333/0001-81");
    }

    [Fact]
    public async Task ToggleActive_FailurePublishesNoSuccess()
    {
        await FillAndSaveAsync(ValidCnpj, "Padaria", TaxRegime.LucroReal);
        _repository.FailWith = new IOException("bloqueado");

        await _viewModel.Rows[0].ToggleActiveCommand.ExecuteAsync(null);

        _notificationRepository.Stored.Select(item => item.Title).Should().Equal("Empresa cadastrada");
    }
}
