using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Documents;

public interface IDocumentProcessor
{
    bool CanProcess(DocumentKind kind);

    Task ProcessAsync(Company company, Period period, Document document);

    Task<string?> CheckMoveAsync(Document document);

    Task MoveAsync(Company company, Period source, Period target, Document document);
}
