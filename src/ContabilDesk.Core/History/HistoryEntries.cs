using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.History;

public sealed record HistoryEntry(ProcessingRun Run, Company Company, Period Period);

public sealed record TrashEntry(Document Document, Company Company, Period Period);
