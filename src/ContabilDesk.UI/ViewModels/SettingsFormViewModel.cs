using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;

namespace ContabilDesk.UI.ViewModels;

public abstract class SettingsFormViewModel : ObservableObject
{
    public abstract string Title { get; }

    public abstract bool IsDirty { get; }

    public abstract string SavedTitle { get; }

    public abstract string SavedMessage { get; }

    public abstract Task<SaveResult> SaveAsync(LedgerService ledger);

    public abstract void ApplyErrors(IEnumerable<ValidationError> errors);
}
