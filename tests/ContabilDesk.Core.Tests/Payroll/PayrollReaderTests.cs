using AwesomeAssertions;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Payroll;

public class PayrollReaderTests
{
    private static PayrollReadResult Read(byte[] content) => PayrollReader.Read(new MemoryStream(content));

    [Fact]
    public void Read_ReadsEveryColumn()
    {
        var result = Read(PayrollSamples.Spreadsheet(["Ana Teste", 3000, 10, 2.5, 1, 100, 50, 220, 2]));

        result.Error.Should().BeEmpty();
        var record = result.Records.Should().ContainSingle().Subject;
        record.EmployeeName.Should().Be("Ana Teste");
        (record.Salary, record.Overtime50Hours, record.Overtime100Hours, record.Absences).Should().Be((3000m, 10m, 2.5m, 1m));
        (record.OtherEarnings, record.OtherDiscounts, record.TransportCost, record.Dependents).Should().Be((100m, 50m, 220m, 2));
    }

    [Fact]
    public void Read_AcceptsBrazilianTextNumbersAndTimeCells()
    {
        var result = Read(PayrollSamples.Spreadsheet(["Ana", "R$ 3.000,50", TimeSpan.FromMinutes(630), "7,5"]));

        var record = result.Records.Single();
        (record.Salary, record.Overtime50Hours, record.Overtime100Hours).Should().Be((3000.50m, 10.5m, 7.5m));
    }

    [Theory]
    [InlineData("3000.50")]
    [InlineData("3,000.50")]
    [InlineData("três mil")]
    public void Read_RefusesAmbiguousNumbers(string salary)
    {
        var result = Read(PayrollSamples.Spreadsheet(new object?[] { "Ana", salary }));

        result.IsRead.Should().BeFalse();
        result.Error.Should().Contain("Linha 2: Salário base: valor inválido");
        result.Records.Should().BeEmpty();
    }

    [Fact]
    public void Read_RefusesTheWholeFileAndListsTheFirstProblems()
    {
        var result = Read(PayrollSamples.Spreadsheet(["Ana", 3000], [null, 2000], ["Bia", null], ["Caio", -1], ["Davi", 2000, null, null, 31]));

        result.Records.Should().BeEmpty();
        result.Error.Should().StartWith("Linha 3: informe o nome do funcionário; Linha 4: informe o salário base").And.Contain("e mais");
    }

    [Fact]
    public void Read_SkipsEmptyRowsAndReportsUnusedColumns()
    {
        var content = PayrollSamples.Spreadsheet(["Nome do cargo", "Funcionário", "Salário base", "Vazia"], ["Caixa", "Ana", 2000], [], [null, "Bia", 2100]);

        var result = Read(content);

        result.Records.Select(record => record.EmployeeName).Should().Equal("Ana", "Bia");
        result.IgnoredColumns.Should().Equal("Nome do cargo");
    }

    [Fact]
    public void Read_RequiresNameAndSalaryColumns() =>
        Read(PayrollSamples.Spreadsheet(["Funcionário"], ["Ana"])).Error.Should().Contain("Salário base");

    [Fact]
    public void Read_RefusesFilesThatAreNotSpreadsheets() =>
        Read([0x50, 0x4B, 0x03, 0x04, 0x00]).Error.Should().Be(PayrollReader.UnreadableMessage);

    [Fact]
    public void Template_HasEveryColumnAndNoEmployee()
    {
        using var content = new MemoryStream();
        PayrollTemplate.Write(content);

        var result = Read(content.ToArray());

        result.Error.Should().Be(PayrollReader.EmptyMessage);
    }
}
