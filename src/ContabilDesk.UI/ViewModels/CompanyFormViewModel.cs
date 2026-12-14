using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Registry;
using ContabilDesk.Core.Validation;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class CompanyFormViewModel : ObservableObject
{
    public static readonly AccountOption DefaultBankAccount = new(string.Empty, "Padrão das Configurações");

    private const TaxRegime NoRegime = (TaxRegime)(-1);
    private const string InvalidMoneyMessage = "Valor inválido. Use vírgula nos centavos, por exemplo 1.234,56.";
    private const string InvalidRateMessage = "Valor inválido. Use vírgula nas casas decimais, por exemplo 7,5.";

    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(20);

    private readonly int _id;
    private readonly ICnpjLookup _lookup;
    private readonly NotificationService _notifications;
    private string? _filledName;
    private TaxRegime? _filledRegime;
    private readonly FormState _initialState;

    public CompanyFormViewModel(ICnpjLookup lookup, NotificationService notifications, bool isLookupEnabled = true, IReadOnlyList<Account>? accounts = null)
    {
        BankAccountOptions = BankOptions(accounts ?? [], string.Empty);
        _selectedBankAccount = DefaultBankAccount;
        IsLookupEnabled = isLookupEnabled;
        _lookup = lookup;
        _notifications = notifications;
        IsActive = true;
        _selectedAnnex = AnnexOption.None;
        _initialState = CaptureState();
    }

    private CompanyFormViewModel(Company company, ICnpjLookup lookup, NotificationService notifications, bool isLookupEnabled, IReadOnlyList<Account> accounts)
    {
        BankAccountOptions = BankOptions(accounts, company.BankAccountCode);
        _selectedBankAccount = BankAccountOptions.First(option => option.Code == company.BankAccountCode);
        IsLookupEnabled = isLookupEnabled;
        _lookup = lookup;
        _notifications = notifications;
        _id = company.Id;
        IsNew = false;
        _cnpjText = Cnpj.Format(company.Cnpj);
        _legalName = company.LegalName;
        _selectedRegime = RegimeOption.Find(company.TaxRegime);
        _selectedAnnex = AnnexOption.Find(company.Annex);
        _rbt12Text = company.Rbt12?.ToString("N2", CultureInfo.CurrentCulture) ?? string.Empty;
        _presumedProfitRateText = company.PresumedProfitRate?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;
        _isActive = company.IsActive;
        _initialState = CaptureState();
    }

    public bool IsNew { get; } = true;

    public bool IsLookupEnabled { get; }

    public string Title => IsNew ? "Nova empresa" : "Editar empresa";

    public IReadOnlyList<RegimeOption> RegimeOptions => RegimeOption.All;

    public IReadOnlyList<AnnexOption> AnnexOptions => AnnexOption.All;

    public IReadOnlyList<AccountOption> BankAccountOptions { get; }

    public bool IsSimplesNacional => SelectedRegime?.Value == TaxRegime.SimplesNacional;

    public bool IsLucroPresumido => SelectedRegime?.Value == TaxRegime.LucroPresumido;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LookupCommand))]
    private string _cnpjText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LookupText))]
    private bool _isLookingUp;

    [ObservableProperty]
    private NoticeKind _lookupKind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLookupNotice))]
    private string? _lookupTitle;

    [ObservableProperty]
    private string? _lookupMessage;

    [ObservableProperty]
    private string _legalName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSimplesNacional))]
    [NotifyPropertyChangedFor(nameof(IsLucroPresumido))]
    private RegimeOption? _selectedRegime;

    [ObservableProperty]
    private AnnexOption _selectedAnnex;

    [ObservableProperty]
    private string _rbt12Text = string.Empty;

    [ObservableProperty]
    private string _presumedProfitRateText = string.Empty;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private string? _cnpjError;

    [ObservableProperty]
    private string? _legalNameError;

    [ObservableProperty]
    private string? _regimeError;

    [ObservableProperty]
    private string? _rbt12Error;

    [ObservableProperty]
    private string? _presumedProfitRateError;

    [ObservableProperty]
    private AccountOption _selectedBankAccount;

    public static CompanyFormViewModel Edit(Company company, ICnpjLookup lookup, NotificationService notifications, bool isLookupEnabled = true, IReadOnlyList<Account>? accounts = null) =>
        new(company, lookup, notifications, isLookupEnabled, accounts ?? []);

    public bool IsDirty => CaptureState() != _initialState;

    public string LookupText => IsLookingUp ? "Buscando..." : "Buscar dados";

    public bool HasLookupNotice => !string.IsNullOrEmpty(LookupTitle);

    public bool TryBuildCompany(out Company company)
    {
        ClearErrors();

        var rbt12Valid = DecimalInput.TryParse(Rbt12Text, allowGrouping: true, out var rbt12);
        var rateValid = DecimalInput.TryParse(PresumedProfitRateText, allowGrouping: false, out var presumedProfitRate);

        if (!IsSimplesNacional)
        {
            rbt12Valid = true;
            rbt12 = null;
        }

        if (!IsLucroPresumido)
        {
            rateValid = true;
            presumedProfitRate = null;
        }

        if (!rbt12Valid)
        {
            Rbt12Error = InvalidMoneyMessage;
        }

        if (!rateValid)
        {
            PresumedProfitRateError = InvalidRateMessage;
        }

        company = new Company
        {
            Id = _id,
            Cnpj = CnpjText,
            LegalName = LegalName,
            TaxRegime = SelectedRegime?.Value ?? NoRegime,
            Annex = IsSimplesNacional ? SelectedAnnex.Value : null,
            Rbt12 = rbt12,
            PresumedProfitRate = presumedProfitRate,
            BankAccountCode = SelectedBankAccount.Code,
            IsActive = IsActive
        };

        return rbt12Valid && rateValid;
    }

    public void ApplyErrors(IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(Company.Cnpj):
                    CnpjError = error.Message;
                    break;
                case nameof(Company.LegalName):
                    LegalNameError = error.Message;
                    break;
                case nameof(Company.TaxRegime):
                    RegimeError = error.Message;
                    break;
                case nameof(Company.Rbt12):
                    Rbt12Error = error.Message;
                    break;
                case nameof(Company.PresumedProfitRate):
                    PresumedProfitRateError = error.Message;
                    break;
            }
        }
    }

    public void ClearErrors()
    {
        CnpjError = null;
        LegalNameError = null;
        RegimeError = null;
        Rbt12Error = null;
        PresumedProfitRateError = null;
    }

    partial void OnCnpjTextChanged(string value)
    {
        CnpjError = null;
        ClearLookup();
    }

    partial void OnLegalNameChanged(string value) => LegalNameError = null;

    partial void OnSelectedRegimeChanged(RegimeOption? value) => RegimeError = null;

    partial void OnRbt12TextChanged(string value) => Rbt12Error = null;

    partial void OnPresumedProfitRateTextChanged(string value) => PresumedProfitRateError = null;

    private bool CanLookup() => IsLookupEnabled && Cnpj.IsValid(CnpjText);

    [RelayCommand(CanExecute = nameof(CanLookup))]
    private async Task LookupAsync()
    {
        var cnpj = Cnpj.Normalize(CnpjText);
        ClearLookup();
        IsLookingUp = true;

        try
        {
            CnpjLookupResult result;

            try
            {
                using var timeout = new CancellationTokenSource(LookupTimeout);
                result = await _lookup.LookupAsync(cnpj, timeout.Token);
            }
            catch (Exception exception)
            {
                Trace.TraceError(exception.ToString());
                result = CnpjLookupResult.Unavailable();
            }

            if (cnpj != Cnpj.Normalize(CnpjText))
            {
                return;
            }

            ShowLookup(result);
            await PublishLookupAsync(cnpj);
        }
        finally
        {
            IsLookingUp = false;
        }
    }

    private Task PublishLookupAsync(string cnpj)
    {
        if (!HasLookupNotice)
        {
            return Task.CompletedTask;
        }

        var kind = LookupKind switch
        {
            NoticeKind.Success => NotificationKind.Success,
            NoticeKind.Warning => NotificationKind.Warning,
            NoticeKind.Error => NotificationKind.Error,
            _ => NotificationKind.Info
        };

        return _notifications.PublishAsync(kind, LookupTitle ?? string.Empty, $"CNPJ {Cnpj.Format(cnpj)}. {LookupMessage}", highlight: false);
    }

    private void ShowLookup(CnpjLookupResult result)
    {
        switch (result.Status)
        {
            case CnpjLookupStatus.Found when result.Registration is { } registration:
                ApplyRegistration(registration);
                break;
            case CnpjLookupStatus.NotFound:
                SetLookup(NoticeKind.Warning, "CNPJ não encontrado na Receita Federal", "Empresas muito recentes podem demorar a aparecer na base. Confira o número ou preencha os dados manualmente.");
                break;
            default:
                SetLookup(NoticeKind.Warning, "Consulta indisponível no momento", "Não foi possível consultar a Receita Federal agora (internet ou serviço fora do ar). Preencha os dados manualmente ou tente novamente mais tarde.");
                break;
        }
    }

    private void ApplyRegistration(CnpjRegistration registration)
    {
        var notes = new List<string>();

        if (string.IsNullOrWhiteSpace(LegalName) || LegalName == _filledName)
        {
            LegalName = registration.LegalName;
            _filledName = registration.LegalName;
        }
        else if (!SameName(LegalName, registration.LegalName))
        {
            notes.Add($"Razão social na Receita: {registration.LegalName}.");
        }

        var suggestion = registration.SuggestRegime();

        if (suggestion is null)
        {
            if (SelectedRegime is null)
            {
                notes.Add("A Receita não informa o regime tributário: escolha manualmente.");
            }
        }
        else
        {
            var option = RegimeOption.Find(suggestion.Regime);

            if (SelectedRegime is null || SelectedRegime.Value == _filledRegime)
            {
                SelectedRegime = option;
                _filledRegime = suggestion.Regime;
                notes.Add($"Regime sugerido: {option.Label} ({suggestion.Basis}).");
            }
            else if (SelectedRegime.Value != suggestion.Regime)
            {
                notes.Add($"A Receita indica {option.Label} ({suggestion.Basis}); confira o regime escolhido.");
            }
        }

        notes.Add($"Confira os dados antes de salvar. Fonte: {registration.Source}.");

        if (registration.IsActive)
        {
            SetLookup(NoticeKind.Info, "Dados encontrados na Receita Federal", string.Join(' ', notes));
        }
        else
        {
            SetLookup(NoticeKind.Warning, $"Situação cadastral: {registration.Situation}", string.Join(' ', notes));
        }
    }

    private void SetLookup(NoticeKind kind, string title, string message)
    {
        LookupKind = kind;
        LookupTitle = title;
        LookupMessage = message;
    }

    private void ClearLookup()
    {
        LookupTitle = null;
        LookupMessage = null;
    }

    private static bool SameName(string first, string second) =>
        string.Compare(Collapse(first), Collapse(second), CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;

    private static string Collapse(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private FormState CaptureState() => new(
        CnpjText.Trim(),
        LegalName.Trim(),
        SelectedRegime?.Value,
        SelectedAnnex.Value,
        Rbt12Text.Trim(),
        PresumedProfitRateText.Trim(),
        SelectedBankAccount.Code,
        IsActive);

    private static IReadOnlyList<AccountOption> BankOptions(IReadOnlyList<Account> accounts, string current)
    {
        var options = AccountOption.List(accounts, current).Prepend(DefaultBankAccount).ToList();

        if (options.All(option => option.Code != current))
        {
            options.Add(new AccountOption(current, current));
        }

        return options;
    }

    private readonly record struct FormState(
        string Cnpj,
        string LegalName,
        TaxRegime? Regime,
        SimplesAnnex? Annex,
        string Rbt12,
        string PresumedProfitRate,
        string BankAccount,
        bool IsActive);
}
