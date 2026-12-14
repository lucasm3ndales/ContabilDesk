using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Accounting;

public class LedgerServiceTests
{
    private const string Bank = FakeAccountingTablesProvider.Bank;
    private const string Fees = FakeAccountingTablesProvider.BankFees;
    private const string Rent = FakeAccountingTablesProvider.Rent;

    private readonly FakeLedgerRepository _repository = new();
    private readonly FakeAccountingFiles _files = new();
    private readonly LedgerService _service;

    public LedgerServiceTests()
    {
        _service = new LedgerService(_repository, _files);
    }

    private async Task<LedgerAccount> AccountAsync(string code)
    {
        await _service.SeedAsync();
        return _repository.StoredAccounts.Single(account => account.Code == code).Clone();
    }

    private async Task<KeywordRule> RuleAsync(string keyword)
    {
        await _service.SeedAsync();
        return _repository.StoredRules.Single(rule => rule.Keyword == keyword).Clone();
    }

    [Fact]
    public async Task Load_SeedsFilesOnlyWhileThereIsNoAccount()
    {
        var first = await _service.LoadAsync();
        var second = await _service.LoadAsync();

        _files.Loads.Should().Be(1);
        first.Accounts.Should().HaveCount(5);
        second.Rules.Select(rule => rule.Keyword).Should().Equal("TARIFA", "ALUGUEL", "TARIFA ESPECIAL");
        (second.BankAccount, second.CustomersAccount, second.SuppliersAccount).Should().Be((Bank, FakeAccountingTablesProvider.Customers, FakeAccountingTablesProvider.Suppliers));
    }

    [Fact]
    public async Task Seed_KeepsOnlyOneRepeatedRule()
    {
        _files.Defaults = _files.Defaults with { Rules = [new("Tarifa", RuleDirection.Debit, Fees), new("TARIFA", RuleDirection.Debit, Rent)] };

        await _service.SeedAsync();

        _repository.StoredRules.Should().ContainSingle().Which.AccountCode.Should().Be(Fees);
    }

    [Fact]
    public async Task Load_SkipsInactiveRulesButKeepsInactiveAccounts()
    {
        await _service.SetRuleActiveAsync((await RuleAsync("ALUGUEL")).Id, false);
        await _service.SetRuleActiveAsync((await RuleAsync("TARIFA ESPECIAL")).Id, false);
        await _service.SetAccountActiveAsync((await AccountAsync(Rent)).Id, false);

        var tables = await _service.LoadAsync();

        _repository.StoredAccounts.Single(account => account.Code == Rent).IsActive.Should().BeFalse();
        tables.Rules.Select(item => item.Keyword).Should().Equal("TARIFA");
        tables.Accounts.Should().Contain(account => account.Code == Rent);
    }

    [Fact]
    public async Task Load_WithoutPostingAccountsExplainsWhereChoosingHappens()
    {
        await _repository.ApplyAsync(new LedgerChanges([new LedgerAccount { Code = "1", Name = "Banco" }], []));

        var action = () => _service.LoadAsync();

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Be(LedgerService.MissingPostingMessage);
    }

    [Theory]
    [InlineData("", "Nome", "Code")]
    [InlineData("   ", "Nome", "Code")]
    [InlineData("9.9", "  ", "Name")]
    public async Task SaveAccount_RequiresCodeAndName(string code, string name, string field)
    {
        var result = await _service.SaveAccountAsync(new LedgerAccount { Code = code, Name = name });

        result.Errors.Should().ContainSingle().Which.Field.Should().Be(field);
    }

    [Theory]
    [InlineData(LedgerService.CodeMaxLength, true)]
    [InlineData(LedgerService.CodeMaxLength + 1, false)]
    public async Task SaveAccount_LimitsTheCodeLength(int length, bool isAccepted)
    {
        var result = await _service.SaveAccountAsync(new LedgerAccount { Code = new string('1', length), Name = "Conta" });

        result.IsSuccess.Should().Be(isAccepted);
    }

    [Fact]
    public async Task SaveAccount_TrimsAndRefusesARepeatedCode()
    {
        await _service.SeedAsync();

        var created = await _service.SaveAccountAsync(new LedgerAccount { Code = " 9.9 ", Name = " Nova " });
        var repeated = await _service.SaveAccountAsync(new LedgerAccount { Code = "9.9", Name = "Outra" });

        created.IsSuccess.Should().BeTrue();
        _repository.StoredAccounts.Single(account => account.Code == "9.9").Name.Should().Be("Nova");
        repeated.Errors.Should().ContainSingle().Which.Field.Should().Be(nameof(LedgerAccount.Code));
    }

    [Theory]
    [InlineData(Bank)]
    [InlineData(Rent)]
    public async Task SaveAccount_RefusesChangingTheCodeOfAnAccountInUse(string code)
    {
        var account = await AccountAsync(code);
        account.Code = "0.0";

        var result = await _service.SaveAccountAsync(account);

        result.Errors.Should().ContainSingle().Which.Field.Should().Be(nameof(LedgerAccount.Code));
        _repository.StoredAccounts.Single(stored => stored.Id == account.Id).Code.Should().Be(code);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task SaveAccount_ChangesTheCodeOnlyWhileThereIsNoEntry(bool hasEntry, bool changes)
    {
        await _service.SeedAsync();
        await _service.SaveAccountAsync(new LedgerAccount { Code = "9.9", Name = "Nova" });
        var account = _repository.StoredAccounts.Single(stored => stored.Code == "9.9").Clone();
        account.Code = "9.8";

        if (hasEntry)
        {
            _repository.EntryCodes.Add("9.9");
        }

        var result = await _service.SaveAccountAsync(account);

        result.IsSuccess.Should().Be(changes);
        _repository.StoredAccounts.Single(stored => stored.Id == account.Id).Code.Should().Be(changes ? "9.8" : "9.9");
    }

    [Theory]
    [InlineData(Bank, "usada nos lançamentos")]
    [InlineData(Rent, "2 regra(s)")]
    public async Task SetAccountActive_RefusesInactivatingAnAccountInUse(string code, string expected)
    {
        var account = await AccountAsync(code);

        var result = await _service.SetAccountActiveAsync(account.Id, false);

        result.Errors.Should().ContainSingle().Which.Message.Should().Contain(expected);
        _repository.StoredAccounts.Single(stored => stored.Id == account.Id).IsActive.Should().BeTrue();
    }

    [Theory]
    [InlineData("tarifa", RuleDirection.Debit)]
    [InlineData("Tarífa!", RuleDirection.Debit)]
    [InlineData("TARIFA", RuleDirection.Both)]
    public async Task SaveRule_RefusesAKeywordThatOverlapsAnother(string keyword, RuleDirection direction)
    {
        await _service.SeedAsync();

        var result = await _service.SaveRuleAsync(new KeywordRule { Keyword = keyword, Direction = direction, AccountCode = Fees });

        result.Errors.Should().ContainSingle().Which.Field.Should().Be(nameof(KeywordRule.Keyword));
    }

    [Fact]
    public async Task SaveRule_AllowsTheSameKeywordInTheOtherDirection()
    {
        await _service.SeedAsync();

        var result = await _service.SaveRuleAsync(new KeywordRule { Keyword = "TARIFA", Direction = RuleDirection.Credit, AccountCode = Fees });

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("", Fees, "Keyword")]
    [InlineData("!!!", Fees, "Keyword")]
    [InlineData("NOVA", "", "AccountCode")]
    [InlineData("NOVA", "99", "AccountCode")]
    public async Task SaveRule_RequiresKeywordAndActiveAccount(string keyword, string account, string field)
    {
        await _service.SeedAsync();

        var result = await _service.SaveRuleAsync(new KeywordRule { Keyword = keyword, AccountCode = account });

        result.Errors.Should().ContainSingle().Which.Field.Should().Be(field);
    }

    [Fact]
    public async Task SetRuleActive_DoesNotReactivateARuleWhoseAccountIsInactive()
    {
        var rule = await RuleAsync("TARIFA");
        await _service.SetRuleActiveAsync(rule.Id, false);
        await _service.SetAccountActiveAsync((await AccountAsync(Fees)).Id, false);

        var result = await _service.SetRuleActiveAsync(rule.Id, true);

        result.Errors.Should().ContainSingle().Which.Message.Should().Contain("inativa");
        _repository.StoredRules.Single(stored => stored.Id == rule.Id).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task ListAccounts_SearchesWithoutAccentAndSeparatesInactive()
    {
        var fees = await AccountAsync(Fees);
        await _service.SaveAccountAsync(new LedgerAccount { Code = "9.9", Name = "Água e esgoto" });
        await _service.SetAccountActiveAsync((await AccountAsync("9.9")).Id, false);

        (await _service.ListAccountsAsync(new LedgerFilter("bancarias tarifas"))).Should().ContainSingle().Which.Code.Should().Be(fees.Code);
        (await _service.ListAccountsAsync(new LedgerFilter("agua"))).Should().BeEmpty();
        (await _service.ListAccountsAsync(new LedgerFilter("agua", InactiveOnly: true))).Should().ContainSingle();
    }

    [Fact]
    public async Task ListRules_SearchesAccountName()
    {
        await _service.SeedAsync();

        var rules = await _service.ListRulesAsync(new LedgerFilter("aluguel"));

        rules.Select(rule => rule.Keyword).Should().Equal("ALUGUEL", "TARIFA ESPECIAL");
    }

    [Fact]
    public async Task SavePostingAccounts_RequiresThreeActiveAccounts()
    {
        await _service.SeedAsync();

        var result = await _service.SavePostingAccountsAsync(new PostingAccounts("", "99", Bank));

        result.Errors.Select(error => error.Field).Should().Equal(nameof(PostingAccounts.Bank), nameof(PostingAccounts.Customers));
        _repository.Posting.Bank.Should().Be(Bank);
    }

    [Fact]
    public async Task Import_AddsUpdatesAndNeverRemoves()
    {
        await _service.SeedAsync();
        _files.Import = new AccountingImport(
            [new Account(Fees, "Tarifas e pacotes"), new Account("7.7", "Condomínio")],
            "7.7",
            null,
            null,
            [new ClassificationRule("TARIFA", RuleDirection.Debit, "7.7"), new ClassificationRule("CONDOMINIO", RuleDirection.Debit, "7.7")]);

        var summary = await _service.ImportAsync(["parametros.json"]);

        summary.Should().Be(new ImportSummary(1, 1, 1, 1));
        _repository.StoredAccounts.Should().HaveCount(6);
        _repository.StoredRules.Should().HaveCount(4);
        _repository.Posting.Should().Be(new PostingAccounts("7.7", FakeAccountingTablesProvider.Customers, FakeAccountingTablesProvider.Suppliers));
    }

    [Theory]
    [InlineData("99", "NOVA", RuleDirection.Debit, "não existe")]
    [InlineData(Fees, "TARIFA", RuleDirection.Both, "conflita")]
    [InlineData(Fees, "", RuleDirection.Debit, "palavra-chave")]
    public async Task Import_WithAProblemChangesNothing(string account, string keyword, RuleDirection direction, string expected)
    {
        await _service.SeedAsync();
        _files.Import = new AccountingImport([new Account("7.7", "Nova")], null, null, null, [new ClassificationRule(keyword, direction, account)]);

        var action = () => _service.ImportAsync(["parametros.json"]);

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Contain(expected);
        _repository.StoredAccounts.Should().NotContain(stored => stored.Code == "7.7");
    }

    [Fact]
    public async Task Import_WithoutContentIsRefused()
    {
        var action = () => _service.ImportAsync(["vazio.json"]);

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Be(LedgerService.EmptyImportMessage);
    }

    [Fact]
    public async Task Account_UsedAsTheBankOfACompanyCannotBeInactivated()
    {
        var account = await AccountAsync(Rent);
        await _service.SetRuleActiveAsync((await RuleAsync("ALUGUEL")).Id, false);
        await _service.SetRuleActiveAsync((await RuleAsync("TARIFA ESPECIAL")).Id, false);
        _repository.CompanyCodes.Add(Rent);

        var result = await _service.SetAccountActiveAsync(account.Id, false);

        result.Errors.Should().ContainSingle().Which.Message.Should().Contain("conta do banco de 1 empresa");
        (await _service.IsAccountUsedAsync(Rent)).Should().BeTrue();
    }

    [Fact]
    public async Task Accounts_AreListedByTheValueOfEachPartOfTheCode()
    {
        await _service.SaveAccountAsync(new LedgerAccount { Code = "9.10", Name = "Dez" });
        await _service.SaveAccountAsync(new LedgerAccount { Code = "9.9", Name = "Nove" });

        var listed = await _service.ListAccountsAsync(new LedgerFilter());

        listed.Select(account => account.Code).Where(code => code.StartsWith('9')).Should().Equal("9.9", "9.10");
    }
}
