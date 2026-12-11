using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeAccountingTablesProvider : IAccountingTablesProvider
{
    public const string Bank = "1.1.1.02";
    public const string Customers = "1.1.2.01";
    public const string Suppliers = "2.1.1.01";
    public const string BankFees = "4.2.1.01";
    public const string Rent = "4.1.1.01";

    public AccountingTables Tables { get; set; } = new(
        [
            new Account(Bank, "Bancos"),
            new Account(Customers, "Clientes"),
            new Account(Suppliers, "Fornecedores"),
            new Account(BankFees, "Tarifas bancárias"),
            new Account(Rent, "Aluguel")
        ],
        Bank,
        Customers,
        Suppliers,
        [
            new ClassificationRule("TARIFA", RuleDirection.Debit, BankFees),
            new ClassificationRule("ALUGUEL", RuleDirection.Debit, Rent),
            new ClassificationRule("TARIFA ESPECIAL", RuleDirection.Debit, Rent)
        ]);

    public Exception? FailWith { get; set; }

    public Task<AccountingTables> LoadAsync() => FailWith is null ? Task.FromResult(Tables) : Task.FromException<AccountingTables>(FailWith);
}
