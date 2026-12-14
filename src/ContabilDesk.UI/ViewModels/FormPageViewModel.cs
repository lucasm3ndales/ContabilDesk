using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public abstract class FormPageViewModel<TForm> : PageViewModel
    where TForm : class, IEditForm
{
    private TForm? _form;
    private bool _isAsking;

    protected FormPageViewModel(IDialogService dialogs)
    {
        Dialogs = dialogs;
        BackCommand = new AsyncRelayCommand(BackAsync);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
    }

    public IAsyncRelayCommand BackCommand { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public TForm? Form
    {
        get => _form;
        protected set
        {
            if (SetProperty(ref _form, value))
            {
                OnPropertyChanged(nameof(IsListing));
                OnPropertyChanged(nameof(IsEditing));
            }
        }
    }

    public bool IsListing => Form is null;

    public bool IsEditing => Form is not null;

    protected IDialogService Dialogs { get; }

    public override async Task<bool> ConfirmLeaveAsync()
    {
        if (Form?.IsDirty != true)
        {
            return true;
        }

        if (_isAsking)
        {
            return false;
        }

        _isAsking = true;

        try
        {
            var discard = await Dialogs.ConfirmAsync(
                "Descartar as alterações?",
                "Há alterações que ainda não foram salvas. Se continuar, elas serão perdidas.",
                "Descartar",
                "Continuar editando");

            if (discard)
            {
                Form = null;
            }

            return discard;
        }
        finally
        {
            _isAsking = false;
        }
    }

    protected abstract Task SaveAsync();

    protected Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return Dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    private async Task BackAsync()
    {
        if (Form is not null && await ConfirmLeaveAsync())
        {
            Form = null;
        }
    }
}
