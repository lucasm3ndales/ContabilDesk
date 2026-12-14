using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Issues;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Issues;

public sealed class IssueServiceTests
{
    private readonly FakeIssueRepository _issues = new();
    private readonly FakeDocumentRepository _documents = new();
    private readonly IssueService _service;

    public IssueServiceTests() => _service = new IssueService(_issues, _documents);

    private async Task<Issue> AddAsync(int? documentId = null)
    {
        var issue = new Issue { PeriodId = 1, Code = "X", Description = "Conferir", DocumentId = documentId };
        await _issues.AddAsync(issue);
        return issue;
    }

    private async Task<Document> AddDocumentAsync(DocumentStatus status)
    {
        var document = new Document { PeriodId = 1, OriginalName = "a.xml", Status = status };
        await _documents.AddAsync(document);
        return document;
    }

    [Fact]
    public async Task List_HidesIssuesOfFilesInTheTrash()
    {
        var kept = await AddDocumentAsync(DocumentStatus.Validated);
        var trashed = await AddDocumentAsync(DocumentStatus.Trashed);
        await AddAsync(kept.Id);
        await AddAsync(trashed.Id);
        await AddAsync();

        var listed = await _service.ListAsync(1);

        listed.Select(issue => issue.DocumentId).Should().BeEquivalentTo(new int?[] { kept.Id, null });
    }

    [Fact]
    public async Task Save_StoresTheReviewAndTheTrimmedNote()
    {
        var issue = await AddAsync();

        var result = await _service.SaveAsync(issue.Id, true, "  Conferido com o cliente  ");

        result.IsSuccess.Should().BeTrue();
        var stored = _issues.Stored.Single();
        (stored.IsReviewed, stored.Note).Should().Be((true, "Conferido com o cliente"));
    }

    [Fact]
    public async Task Save_RefusesLongNotesAndMissingIssues()
    {
        var issue = await AddAsync();

        var tooLong = await _service.SaveAsync(issue.Id, false, new string('a', IssueService.NoteMaxLength + 1));
        var missing = await _service.SaveAsync(999, false, "x");

        tooLong.Errors.Single().Field.Should().Be(nameof(Issue.Note));
        missing.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task SetReviewed_ChangesOnlyTheReview()
    {
        var issue = await AddAsync();

        await _service.SetReviewedAsync(issue.Id, true);

        _issues.Stored.Single().IsReviewed.Should().BeTrue();
    }
}
