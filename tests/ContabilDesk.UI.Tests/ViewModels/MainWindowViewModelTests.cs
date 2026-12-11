using AwesomeAssertions;
using ContabilDesk.Core.Settings;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.UI.Tests.ViewModels;

public class MainWindowViewModelTests
{
    private readonly TestContext _context = new();

    private MainWindowViewModel ViewModel => _context.MainWindow;

    [Fact]
    public async Task Start_OpensCompaniesWithoutSelectionBar()
    {
        await ViewModel.StartAsync();

        ViewModel.CurrentPage.Should().BeSameAs(_context.Companies);
        ViewModel.ShowSelectionBar.Should().BeFalse();
    }

    [Fact]
    public async Task Navigate_ToClosingPageShowsSelectionBarWithFreshCompanies()
    {
        await ViewModel.StartAsync();
        await _context.AddCompanyAsync();

        await ViewModel.NavigateAsync(PageKeys.Closing, "Folha");

        ViewModel.ShowSelectionBar.Should().BeTrue();
        ViewModel.CurrentPage.Title.Should().Be("Folha");
        ViewModel.SelectionBar.Companies.Should().ContainSingle();
    }

    [Theory]
    [InlineData(null, "Configurações")]
    [InlineData("other", "Certificados")]
    public async Task Navigate_ToOtherPagesHidesSelectionBar(string? key, string title)
    {
        await ViewModel.StartAsync();
        await ViewModel.NavigateAsync(PageKeys.Closing, "Folha");

        await ViewModel.NavigateAsync(key, title);

        ViewModel.ShowSelectionBar.Should().BeFalse();
        ViewModel.CurrentPage.Title.Should().Be(title);
    }

    [Fact]
    public async Task Navigate_BackToCompaniesReusesTheSamePage()
    {
        await ViewModel.StartAsync();
        await ViewModel.NavigateAsync(PageKeys.Closing, "Folha");

        await ViewModel.NavigateAsync(PageKeys.Companies, "Empresas");

        ViewModel.CurrentPage.Should().BeSameAs(_context.Companies);
    }

    [Fact]
    public void ToggleTheme_PersistsChoice()
    {
        _context.Theme.IsDark = true;

        ViewModel.ToggleThemeCommand.Execute(null);
        _context.Settings.Values[SettingKeys.Theme].Should().Be("light");

        ViewModel.ToggleThemeCommand.Execute(null);
        _context.Settings.Values[SettingKeys.Theme].Should().Be("dark");
    }


    [Fact]
    public async Task Navigate_StaysOnTheFormWhenUserDeclinesToDiscard()
    {
        await ViewModel.StartAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.LegalName = "Rascunho";
        _context.Dialogs.ConfirmAnswer = false;

        await ViewModel.NavigateAsync(PageKeys.Closing, "Folha");

        ViewModel.CurrentPage.Should().BeSameAs(_context.Companies);
        _context.Companies.IsEditing.Should().BeTrue();
        _context.Companies.Form.LegalName.Should().Be("Rascunho");
        _context.Dialogs.Confirmations.Should().ContainSingle();
    }

    [Fact]
    public async Task Navigate_GoesToTheClickedPageWhenUserAcceptsToDiscard()
    {
        await ViewModel.StartAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.LegalName = "Rascunho";
        _context.Dialogs.ConfirmAnswer = true;

        await ViewModel.NavigateAsync(PageKeys.Closing, "Folha");

        ViewModel.CurrentPage.Title.Should().Be("Folha");
        ViewModel.ShowSelectionBar.Should().BeTrue();
        _context.Companies.IsEditing.Should().BeFalse();
    }

    [Fact]
    public async Task Navigate_ClickingEmpresasWhileEditingAsksAndThenShowsTheList()
    {
        await ViewModel.StartAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.LegalName = "Rascunho";
        _context.Dialogs.ConfirmAnswer = true;

        await ViewModel.NavigateAsync(PageKeys.Companies, "Empresas");

        _context.Dialogs.Confirmations.Should().ContainSingle();
        ViewModel.CurrentPage.Should().BeSameAs(_context.Companies);
        _context.Companies.IsListing.Should().BeTrue();
    }

    [Fact]
    public async Task Navigate_WithUntouchedFormGoesStraightAway()
    {
        await ViewModel.StartAsync();
        _context.Companies.NewCompanyCommand.Execute(null);

        await ViewModel.NavigateAsync(PageKeys.Closing, "Folha");

        ViewModel.CurrentPage.Title.Should().Be("Folha");
        _context.Dialogs.Confirmations.Should().BeEmpty();
    }
}
