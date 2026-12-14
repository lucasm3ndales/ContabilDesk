using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.Controls;

public sealed class SearchSelectTests
{
    private static readonly AccountOption[] Accounts =
    [
        new("1.1.1.02", "1.1.1.02 · Bancos"),
        new("4.1.1.01", "4.1.1.01 · Aluguel"),
        new("4.1.2.01", "4.1.2.01 · Água e esgoto"),
        new("4.2.1.01", "4.2.1.01 · Tarifas bancárias")
    ];

    private sealed class Screen
    {
        public SearchSelect Select { get; }

        public Window Window { get; }

        public int Saved { get; private set; }

        public int Left { get; private set; }

        public Screen(IReadOnlyList<object> items)
        {
            Select = new SearchSelect { ItemsSource = items, PlaceholderText = "Selecione a conta", Width = 300 };
            var save = new Button { IsDefault = true };
            save.Click += (_, _) => Saved++;
            var back = new Button { IsCancel = true };
            back.Click += (_, _) => Left++;
            Window = new Window { Width = 600, Height = 500, Content = new StackPanel { Children = { Select, save, back } } };
            Window.Show();
            Render();
        }

        public void Press(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
            Render();
        }

        public void Type(string text)
        {
            Window.KeyTextInput(text);
            Render();
        }

        public void Open()
        {
            Select.Focus();
            Press(PhysicalKey.Enter);
        }
    }

    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Closed_ShowsThePlaceholderAndThenTheChosenItem()
    {
        var screen = new Screen(Accounts);
        var empty = screen.Select.Text;

        screen.Select.SelectedItem = Accounts[1];

        empty.Should().Be("Selecione a conta");
        screen.Select.Text.Should().Be("4.1.1.01 · Aluguel");
    }

    [AvaloniaTheory]
    [InlineData("agua", 1)]
    [InlineData("banc", 2)]
    [InlineData("4.1", 2)]
    [InlineData("xyz", 0)]
    public void Typing_FiltersIgnoringCaseAndAccents(string search, int found)
    {
        var screen = new Screen(Accounts);
        screen.Open();

        screen.Type(search);

        screen.Select.IsOpen.Should().BeTrue();
        screen.Select.FoundItems.Should().HaveCount(found);
    }

    [AvaloniaFact]
    public void Keyboard_ChoosesWithoutSavingTheForm()
    {
        var screen = new Screen(Accounts);
        screen.Open();
        screen.Type("4.");
        screen.Press(PhysicalKey.ArrowDown);

        screen.Press(PhysicalKey.Enter);

        screen.Select.SelectedItem.Should().Be(Accounts[2]);
        screen.Select.IsOpen.Should().BeFalse();
        screen.Saved.Should().Be(0);
    }

    [AvaloniaFact]
    public void Escape_ClosesTheListWithoutLeavingTheForm()
    {
        var screen = new Screen(Accounts);
        screen.Select.SelectedItem = Accounts[0];
        screen.Open();
        screen.Type("alu");

        screen.Press(PhysicalKey.Escape);

        screen.Select.IsOpen.Should().BeFalse();
        screen.Select.SelectedItem.Should().Be(Accounts[0]);
        screen.Left.Should().Be(0);
    }

    [AvaloniaFact]
    public void Reopening_ClearsTheSearchAndHighlightsTheCurrentItem()
    {
        var screen = new Screen(Accounts);
        screen.Select.SelectedItem = Accounts[3];
        screen.Open();
        screen.Type("alu");
        screen.Press(PhysicalKey.Escape);

        screen.Open();

        screen.Select.SearchBox.Text.Should().BeNullOrEmpty();
        screen.Select.FoundItems.Should().HaveCount(4);
        screen.Select.HighlightedItem.Should().Be(Accounts[3]);
    }

    [AvaloniaFact]
    public void LongList_OpensShowingTheCurrentItem()
    {
        var accounts = Enumerable.Range(1, 300).Select(number => new AccountOption($"{number}", $"{number} · Conta {number}")).ToList();
        var screen = new Screen(accounts);
        screen.Select.SelectedItem = accounts[^1];

        screen.Open();
        Render();

        var list = (ListBox)((StackPanel)screen.Select.SearchBox.Parent!).Children[1];
        list.ContainerFromIndex(299).Should().NotBeNull();
        list.ContainerFromIndex(0).Should().BeNull();
    }

    [AvaloniaFact]
    public void Click_ChoosesTheItem()
    {
        var screen = new Screen(Accounts);
        screen.Open();
        var host = TopLevel.GetTopLevel(screen.Select.SearchBox)!;
        var list = (ListBox)((StackPanel)screen.Select.SearchBox.Parent!).Children[1];
        var row = list.ContainerFromIndex(1)!;
        var center = row.TranslatePoint(new Point(row.Bounds.Width / 2, row.Bounds.Height / 2), host)!.Value;

        host.MouseDown(center, MouseButton.Left);
        host.MouseUp(center, MouseButton.Left);
        Render();

        screen.Select.SelectedItem.Should().Be(Accounts[1]);
        screen.Select.IsOpen.Should().BeFalse();
    }

    [AvaloniaTheory]
    [InlineData("11222333")]
    [InlineData("11.222.333")]
    [InlineData("padaria")]
    public void Companies_AreFoundByNameOrCnpjWithOrWithoutMask(string search)
    {
        var screen = new Screen(
        [
            new CompanyOption(new Company { Id = 1, LegalName = "Padaria Pão Quente Ltda", Cnpj = "11222333000181" }),
            new CompanyOption(new Company { Id = 2, LegalName = "Oficina Central Ltda", Cnpj = "90000101000155" })
        ]);
        screen.Open();

        screen.Type(search);

        screen.Select.FoundItems.Should().ContainSingle().Which.As<CompanyOption>().Id.Should().Be(1);
    }
}
