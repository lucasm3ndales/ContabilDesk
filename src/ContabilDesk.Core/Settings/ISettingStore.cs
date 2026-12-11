namespace ContabilDesk.Core.Settings;

public interface ISettingStore
{
    Task<string?> GetAsync(string key);

    Task SetAsync(string key, string value);

    Task RemoveAsync(string key);
}
