using CommunityToolkit.Mvvm.ComponentModel;

namespace ContabilDesk.UI.ViewModels;

public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    public virtual bool RequiresSelection => false;

    public virtual Task ActivateAsync() => Task.CompletedTask;

    public virtual void Deactivate()
    {
    }

    public virtual Task<bool> ConfirmLeaveAsync() => Task.FromResult(true);
}
