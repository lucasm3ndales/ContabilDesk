using System.Diagnostics;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.History;

public sealed class HistoryService(
    IProcessingRunRepository runs,
    IPeriodRepository periods,
    ICompanyRepository companies,
    IDocumentRepository documents,
    TimeProvider timeProvider,
    RunOrigin origin = RunOrigin.User)
{
    public const int MessageMaxLength = 500;
    public const int ListLimit = 2000;

    public long Start() => timeProvider.GetTimestamp();

    public async Task RecordAsync(int periodId, RunKind kind, string message, bool isSuccess = true, long? started = null)
    {
        try
        {
            await runs.AddAsync(new ProcessingRun
            {
                PeriodId = periodId,
                Kind = kind,
                Origin = origin,
                ExecutedAt = timeProvider.GetLocalNow().DateTime,
                IsSuccess = isSuccess,
                DurationMilliseconds = started is { } start ? (long)timeProvider.GetElapsedTime(start).TotalMilliseconds : 0,
                Message = message.Length > MessageMaxLength ? message[..(MessageMaxLength - 1)] + "…" : message
            });
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    public async Task<IReadOnlyList<HistoryEntry>> ListAsync()
    {
        var listed = await runs.ListAsync(ListLimit);
        var (periodIndex, companyIndex) = await LoadContextAsync();

        return listed
            .Where(run => periodIndex.ContainsKey(run.PeriodId))
            .Select(run => new HistoryEntry(run, companyIndex[periodIndex[run.PeriodId].CompanyId], periodIndex[run.PeriodId]))
            .ToList();
    }

    public async Task<IReadOnlyList<TrashEntry>> ListTrashAsync()
    {
        var trashed = await documents.ListTrashedAsync();
        var (periodIndex, companyIndex) = await LoadContextAsync();

        return trashed
            .Where(document => periodIndex.ContainsKey(document.PeriodId))
            .Select(document => new TrashEntry(document, companyIndex[periodIndex[document.PeriodId].CompanyId], periodIndex[document.PeriodId]))
            .ToList();
    }

    private async Task<(Dictionary<int, Period> Periods, Dictionary<int, Company> Companies)> LoadContextAsync()
    {
        var companyIndex = (await companies.ListAsync()).ToDictionary(company => company.Id);
        var periodIndex = (await periods.ListAsync())
            .Where(period => companyIndex.ContainsKey(period.CompanyId))
            .ToDictionary(period => period.Id);

        return (periodIndex, companyIndex);
    }
}
