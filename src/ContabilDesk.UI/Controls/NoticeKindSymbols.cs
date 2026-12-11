using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public static class NoticeKindSymbols
{
    public static FASymbol For(NoticeKind kind) => kind switch
    {
        NoticeKind.Success => FASymbol.Accept,
        NoticeKind.Warning => FASymbol.ImportantFilled,
        NoticeKind.Error => FASymbol.AlertUrgentFilled,
        _ => FASymbol.CommentFilled
    };
}
