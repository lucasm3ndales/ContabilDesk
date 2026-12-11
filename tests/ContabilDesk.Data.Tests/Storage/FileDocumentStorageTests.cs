using AwesomeAssertions;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Storage;

namespace ContabilDesk.Data.Tests.Storage;

public sealed class FileDocumentStorageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabil-storage-{Guid.NewGuid():N}");
    private readonly string _root;
    private readonly FileDocumentStorage _storage;
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    public FileDocumentStorageTests()
    {
        Directory.CreateDirectory(_folder);
        _root = Path.Combine(_folder, "documents");
        _storage = new FileDocumentStorage(_root);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Source(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, content);
        return path;
    }

    private string Absolute(string relative) => Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public async Task Move_RelocatesTheFileToTheTargetMonthAndRemovesTheOldOne()
    {
        var stored = await _storage.StoreAsync(Source("nota.xml", "conteudo"), "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");

        var moved = await _storage.MoveAsync(stored, "11222333000181", new YearMonth(2026, 10), Hash, "nota.xml");

        moved.Should().Be("11222333000181/2026-10/0123456789ab_nota.xml");
        File.ReadAllText(Absolute(moved)).Should().Be("conteudo");
        File.Exists(Absolute(stored)).Should().BeFalse();
    }

    [Fact]
    public async Task Move_ToTheSameMonthChangesNothing()
    {
        var stored = await _storage.StoreAsync(Source("nota.xml", "conteudo"), "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");

        (await _storage.MoveAsync(stored, "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml")).Should().Be(stored);

        File.Exists(Absolute(stored)).Should().BeTrue();
    }

    [Fact]
    public async Task Move_WhenTheTargetAlreadyHasTheFileKeepsItAndDropsTheSource()
    {
        var stored = await _storage.StoreAsync(Source("nota.xml", "conteudo"), "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");
        var existing = await _storage.StoreAsync(Source("nota2.xml", "conteudo"), "11222333000181", new YearMonth(2026, 10), Hash, "nota.xml");

        var moved = await _storage.MoveAsync(stored, "11222333000181", new YearMonth(2026, 10), Hash, "nota.xml");

        moved.Should().Be(existing);
        File.Exists(Absolute(stored)).Should().BeFalse();
        File.ReadAllText(Absolute(moved)).Should().Be("conteudo");
    }

    [Fact]
    public async Task Move_RefusesPathsOutsideTheDocumentsFolder()
    {
        var action = () => _storage.MoveAsync("../fora.txt", "11222333000181", new YearMonth(2026, 10), Hash, "nota.xml");

        await action.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task Store_CopiesIntoCompanyAndMonthFolderAndReturnsARelativePath()
    {
        var source = Source("nota.xml", "conteudo");

        var stored = await _storage.StoreAsync(source, "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");

        stored.Should().Be("11222333000181/2026-11/0123456789ab_nota.xml");
        File.ReadAllText(Absolute(stored)).Should().Be("conteudo");
    }

    [Fact]
    public async Task Store_LeavesTheOriginalUntouched()
    {
        var source = Source("nota.xml", "conteudo");

        await _storage.StoreAsync(source, "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");

        File.ReadAllText(source).Should().Be("conteudo");
    }

    [Fact]
    public async Task Store_SameFileAgainDoesNotFailNorOverwrite()
    {
        var source = Source("nota.xml", "conteudo");
        var first = await _storage.StoreAsync(source, "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");
        File.WriteAllText(Absolute(first), "alterado");

        var second = await _storage.StoreAsync(source, "11222333000181", new YearMonth(2026, 11), Hash, "nota.xml");

        second.Should().Be(first);
        File.ReadAllText(Absolute(second)).Should().Be("alterado");
    }

    [Fact]
    public async Task Store_SameNameWithDifferentContentGetsDifferentFiles()
    {
        var one = await _storage.StoreAsync(Source("a.xml", "um"), "1", new YearMonth(2026, 11), Hash, "nota.xml");
        var two = await _storage.StoreAsync(Source("b.xml", "dois"), "1", new YearMonth(2026, 11), "f" + Hash[1..], "nota.xml");

        one.Should().NotBe(two);
        File.ReadAllText(Absolute(one)).Should().Be("um");
        File.ReadAllText(Absolute(two)).Should().Be("dois");
    }

    [Theory]
    [InlineData("../../fora.xml", "fora.xml")]
    [InlineData("a/b\\c.xml", "c.xml")]
    [InlineData(".oculto", "oculto")]
    [InlineData("   ", "arquivo")]
    [InlineData("rel:at?ório*.xml", "rel_at_ório_.xml")]
    [InlineData("C:\\Users\\Lucas\\nota.xml", "nota.xml")]
    public async Task Store_NeverEscapesTheFolderWhateverTheName(string originalName, string expectedEnd)
    {
        var stored = await _storage.StoreAsync(Source("x.xml", "c"), "1", new YearMonth(2026, 11), Hash, originalName);

        stored.Split('/').Should().HaveCount(3);
        stored.Should().EndWith("_" + expectedEnd);
        Path.GetFullPath(Absolute(stored)).Should().StartWith(Path.GetFullPath(_root));
        File.Exists(Absolute(stored)).Should().BeTrue();
    }

    [Fact]
    public async Task Store_ShortensVeryLongNamesKeepingTheExtension()
    {
        var name = new string('n', 300) + ".xml";

        var stored = await _storage.StoreAsync(Source("x.xml", "c"), "1", new YearMonth(2026, 11), Hash, name);

        Path.GetFileName(stored).Should().EndWith(".xml");
        Path.GetFileName(stored).Length.Should().BeLessThanOrEqualTo(12 + 1 + 120);
        File.Exists(Absolute(stored)).Should().BeTrue();
    }

    [Fact]
    public async Task OpenRead_ReturnsTheStoredContent()
    {
        var stored = await _storage.StoreAsync(Source("nota.xml", "conteudo"), "1", new YearMonth(2026, 11), Hash, "nota.xml");

        await using var stream = await _storage.OpenReadAsync(stored);
        using var reader = new StreamReader(stream);

        (await reader.ReadToEndAsync()).Should().Be("conteudo");
    }

    [Theory]
    [InlineData("../fora.xml")]
    [InlineData("1/../../fora.xml")]
    public async Task OpenRead_RefusesPathsOutsideTheDocumentsFolder(string storedPath)
    {
        File.WriteAllText(Path.Combine(_folder, "fora.xml"), "segredo");

        var action = () => _storage.OpenReadAsync(storedPath);

        await action.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task Store_MissingSourceThrowsInsteadOfCreatingAnEmptyFile()
    {
        var action = () => _storage.StoreAsync(Path.Combine(_folder, "nao-existe.xml"), "1", new YearMonth(2026, 11), Hash, "a.xml");

        await action.Should().ThrowAsync<IOException>();
    }
}
