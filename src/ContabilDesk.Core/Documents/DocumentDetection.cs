using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Documents;

public readonly record struct DocumentDetection(DocumentKind Kind, string Message)
{
    public bool IsRecognized => Kind != DocumentKind.Unknown;
}
