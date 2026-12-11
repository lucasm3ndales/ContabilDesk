using System.Globalization;
using AwesomeAssertions;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Registry;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public class CompanyFormLookupTests
{
    private const string ValidCnpj = "11.222.333/0001-81";

    private readonly FakeCnpjLookup _lookup = new();
    private readonly FakeNotificationRepository _notificationRepository = new();
    private readonly NotificationService _notifications;
    private readonly CompanyFormViewModel _form;

    public CompanyFormLookupTests()
    {
        var culture = new CultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;

        _notifications = new NotificationService(_notificationRepository, new FixedTimeProvider(TestContext.Now));
        _form = new CompanyFormViewModel(_lookup, _notifications) { CnpjText = ValidCnpj };
    }

    private static CnpjRegistration Registration(
        string name = "PADARIA PAO QUENTE LTDA",
        bool isActive = true,
        string situation = "ATIVA",
        bool simples = false,
        params (int Year, string Form)[] history) =>
        new(name, isActive, situation, simples, false, history.Select(entry => new TaxRegimeEntry(entry.Year, entry.Form)).ToList(), "BrasilAPI");

    private async Task LookupAsync() => await _form.LookupCommand.ExecuteAsync(null);

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("11.222.333/0001-82")]
    public void Lookup_IsDisabledForInvalidCnpj(string cnpj)
    {
        _form.CnpjText = cnpj;

        _form.LookupCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void Lookup_IsEnabledForValidNumericAndAlphanumericCnpj()
    {
        _form.LookupCommand.CanExecute(null).Should().BeTrue();

        _form.CnpjText = "12.ABC.345/01DE-35";

        _form.LookupCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Lookup_SendsOnlyTheNormalizedCnpj()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration());

        await LookupAsync();

        _lookup.Calls.Should().Equal("11222333000181");
    }

    [Fact]
    public async Task Lookup_FillsEmptyNameAndRegimeAndExplainsTheSuggestion()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration(history: (2024, "LUCRO PRESUMIDO")));

        await LookupAsync();

        _form.LegalName.Should().Be("PADARIA PAO QUENTE LTDA");
        _form.SelectedRegime!.Value.Should().Be(TaxRegime.LucroPresumido);
        _form.HasLookupNotice.Should().BeTrue();
        _form.LookupKind.Should().Be(NoticeKind.Info);
        _form.LookupMessage.Should().Contain("Lucro Presumido").And.Contain("ECF 2024").And.Contain("Confira").And.Contain("BrasilAPI");
    }

    [Fact]
    public async Task Lookup_SuggestsSimplesNacionalForOptants()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration(simples: true));

        await LookupAsync();

        _form.SelectedRegime!.Value.Should().Be(TaxRegime.SimplesNacional);
        _form.IsSimplesNacional.Should().BeTrue();
    }

    [Fact]
    public async Task Lookup_NeverOverwritesWhatTheUserTyped()
    {
        _form.LegalName = "Meu nome digitado";
        _form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroReal);
        _lookup.Result = CnpjLookupResult.Found(Registration(history: (2024, "LUCRO PRESUMIDO")));

        await LookupAsync();

        _form.LegalName.Should().Be("Meu nome digitado");
        _form.SelectedRegime!.Value.Should().Be(TaxRegime.LucroReal);
        _form.LookupMessage.Should().Contain("Razão social na Receita: PADARIA PAO QUENTE LTDA")
            .And.Contain("A Receita indica Lucro Presumido");
    }

    [Fact]
    public async Task Lookup_DoesNotWarnWhenNameDiffersOnlyByCaseAccentOrSpaces()
    {
        _form.LegalName = "Padaria  Pão Quente Ltda";
        _form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroReal);
        _lookup.Result = CnpjLookupResult.Found(Registration(history: (2024, "LUCRO REAL")));

        await LookupAsync();

        _form.LookupMessage.Should().NotContain("Razão social na Receita").And.NotContain("A Receita indica");
    }

    [Fact]
    public async Task Lookup_AsksToChooseRegimeWhenReceitaHasNoInformation()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration());

        await LookupAsync();

        _form.SelectedRegime.Should().BeNull();
        _form.LookupMessage.Should().Contain("escolha manualmente");
    }

    [Fact]
    public async Task Lookup_WarnsWhenCompanyIsNotActive()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration(isActive: false, situation: "BAIXADA"));

        await LookupAsync();

        _form.LookupKind.Should().Be(NoticeKind.Warning);
        _form.LookupTitle.Should().Contain("BAIXADA");
        _form.LegalName.Should().Be("PADARIA PAO QUENTE LTDA");
    }

    [Fact]
    public async Task Lookup_WarnsWhenCnpjWasNotFoundAndLeavesFieldsAlone()
    {
        _lookup.Result = CnpjLookupResult.NotFound();

        await LookupAsync();

        _form.LookupKind.Should().Be(NoticeKind.Warning);
        _form.LookupTitle.Should().Contain("não encontrado");
        _form.LegalName.Should().BeEmpty();
        _form.SelectedRegime.Should().BeNull();
    }

    [Fact]
    public async Task Lookup_WarnsWhenServiceIsUnavailable()
    {
        _lookup.Result = CnpjLookupResult.Unavailable();

        await LookupAsync();

        _form.LookupKind.Should().Be(NoticeKind.Warning);
        _form.LookupTitle.Should().Contain("indisponível");
    }

    [Fact]
    public async Task Lookup_TurnsUnexpectedExceptionIntoUnavailableNotice()
    {
        _lookup.FailWith = new InvalidOperationException("bug");

        var action = LookupAsync;

        await action.Should().NotThrowAsync();
        _form.LookupTitle.Should().Contain("indisponível");
        _form.IsLookingUp.Should().BeFalse();
    }

    [Fact]
    public async Task Lookup_ShowsRunningStateAndBlocksSecondCall()
    {
        _lookup.Gate = new TaskCompletionSource();
        _lookup.Result = CnpjLookupResult.Found(Registration());

        var running = LookupAsync();

        _form.IsLookingUp.Should().BeTrue();
        _form.LookupText.Should().Be("Buscando...");
        _form.LookupCommand.CanExecute(null).Should().BeFalse();

        _lookup.Gate.SetResult();
        await running;

        _form.IsLookingUp.Should().BeFalse();
        _form.LookupText.Should().Be("Buscar dados");
        _form.LookupCommand.CanExecute(null).Should().BeTrue();
        _lookup.Calls.Should().ContainSingle();
    }

    [Fact]
    public async Task Lookup_DiscardsResultWhenCnpjChangedMeanwhile()
    {
        _lookup.Gate = new TaskCompletionSource();
        _lookup.Result = CnpjLookupResult.Found(Registration());

        var running = LookupAsync();
        _form.CnpjText = "12.ABC.345/01DE-35";
        _lookup.Gate.SetResult();
        await running;

        _form.LegalName.Should().BeEmpty();
        _form.SelectedRegime.Should().BeNull();
        _form.HasLookupNotice.Should().BeFalse();
    }

    [Fact]
    public async Task Notice_DisappearsWhenCnpjIsEdited()
    {
        _lookup.Result = CnpjLookupResult.NotFound();
        await LookupAsync();
        _form.HasLookupNotice.Should().BeTrue();

        _form.CnpjText = "12.ABC.345/01DE-35";

        _form.HasLookupNotice.Should().BeFalse();
    }

    [Fact]
    public async Task Lookup_FillingRegimeClearsItsPreviousError()
    {
        _form.ApplyErrors([new ValidationError(nameof(Company.TaxRegime), "Selecione o regime tributário.")]);
        _lookup.Result = CnpjLookupResult.Found(Registration(simples: true));

        await LookupAsync();

        _form.RegimeError.Should().BeNull();
    }

    [Fact]
    public async Task Lookup_WorksWhenEditingAnExistingCompany()
    {
        var company = new Company { Id = 7, Cnpj = "11222333000181", LegalName = "Nome antigo", TaxRegime = TaxRegime.LucroReal };
        var form = CompanyFormViewModel.Edit(company, _lookup, _notifications);
        _lookup.Result = CnpjLookupResult.Found(Registration(history: (2024, "LUCRO REAL")));

        await form.LookupCommand.ExecuteAsync(null);

        form.LegalName.Should().Be("Nome antigo");
        form.LookupMessage.Should().Contain("Razão social na Receita");
        form.TryBuildCompany(out var built).Should().BeTrue();
        built.Id.Should().Be(7);
    }

    [Fact]
    public async Task Lookup_ReplacesWhatAPreviousLookupFilledWhenCnpjIsCorrected()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration("EMPRESA ERRADA SA", history: (2024, "LUCRO REAL")));
        await LookupAsync();

        _form.CnpjText = "12.ABC.345/01DE-35";
        _lookup.Result = CnpjLookupResult.Found(Registration("EMPRESA CERTA LTDA", simples: true));
        await LookupAsync();

        _form.LegalName.Should().Be("EMPRESA CERTA LTDA");
        _form.SelectedRegime!.Value.Should().Be(TaxRegime.SimplesNacional);
    }

    [Fact]
    public async Task Lookup_KeepsWhatTheUserChangedAfterAPreviousLookup()
    {
        _lookup.Result = CnpjLookupResult.Found(Registration("EMPRESA ERRADA SA", history: (2024, "LUCRO REAL")));
        await LookupAsync();
        _form.LegalName = "Nome ajustado por mim";
        _form.SelectedRegime = RegimeOption.Find(TaxRegime.LucroPresumido);

        _form.CnpjText = "12.ABC.345/01DE-35";
        _lookup.Result = CnpjLookupResult.Found(Registration("EMPRESA CERTA LTDA", simples: true));
        await LookupAsync();

        _form.LegalName.Should().Be("Nome ajustado por mim");
        _form.SelectedRegime!.Value.Should().Be(TaxRegime.LucroPresumido);
        _form.LookupMessage.Should().Contain("EMPRESA CERTA LTDA").And.Contain("A Receita indica Simples Nacional");
    }

    [Fact]
    public async Task Lookup_FoundIsRecordedInTheHistoryWithoutAToast()
    {
        var highlights = new List<bool>();
        _notifications.Published += (_, highlight) => highlights.Add(highlight);
        _lookup.Result = CnpjLookupResult.Found(Registration());

        await LookupAsync();

        var stored = _notificationRepository.Stored.Should().ContainSingle().Subject;
        stored.Title.Should().Be(_form.LookupTitle);
        stored.Message.Should().StartWith("CNPJ 11.222.333/0001-81. ");
        highlights.Should().Equal(false);
    }

    [Fact]
    public async Task Lookup_NotFoundIsRecordedAsWarning()
    {
        _lookup.Result = CnpjLookupResult.NotFound();

        await LookupAsync();

        var stored = _notificationRepository.Stored.Should().ContainSingle().Subject;
        stored.Kind.Should().Be(NotificationKind.Warning);
        stored.Title.Should().Be("CNPJ não encontrado na Receita Federal");
    }

    [Fact]
    public async Task Lookup_UnavailableIsRecordedAsWarning()
    {
        _lookup.Result = CnpjLookupResult.Unavailable();

        await LookupAsync();

        _notificationRepository.Stored.Should().ContainSingle().Which.Kind.Should().Be(NotificationKind.Warning);
    }

    [Fact]
    public async Task Lookup_StillWorksWhenTheHistoryCannotBeSaved()
    {
        _notificationRepository.FailWith = new IOException("disco cheio");
        _lookup.Result = CnpjLookupResult.Found(Registration());

        await LookupAsync();

        _form.LegalName.Should().Be("PADARIA PAO QUENTE LTDA");
        _form.HasLookupNotice.Should().BeTrue();
    }

    [Fact]
    public async Task Lookup_DiscardedBecauseCnpjChangedIsNotRecorded()
    {
        var gate = new TaskCompletionSource();
        _lookup.Gate = gate;
        _lookup.Result = CnpjLookupResult.Found(Registration());

        var pending = LookupAsync();
        _form.CnpjText = "12.ABC.345/01DE-35";
        gate.SetResult();
        await pending;

        _notificationRepository.Stored.Should().BeEmpty();
    }
}
