using MailArchiver.Services.Core;
using Xunit;

namespace MailArchiver.Tests.Services;

/// <summary>
/// Unit tests for <see cref="EmailFilterSql"/> query parsing. These assert the
/// SQL shape of an unprefixed domain/address search (issue #626) without a
/// database: <c>to:example.com</c> already used a substring <c>POSITION</c>
/// check, but a bare <c>example.com</c> was sent only to <c>to_tsquery</c>,
/// which does not match <c>user@example.com</c>.
/// </summary>
public class EmailFilterSqlSearchTests
{
    [Fact]
    public void ParseSearchTerm_UnprefixedDomain_GoesToPhraseSubstringPath()
    {
        var (tsQuery, phrases, fieldSearches, fieldPhrases) =
            EmailFilterSql.ParseSearchTermForTsQuery("example.com");

        Assert.True(string.IsNullOrEmpty(tsQuery));
        Assert.Equal(new[] { "example.com" }, phrases);
        Assert.Empty(fieldSearches);
        Assert.Empty(fieldPhrases);
    }

    [Fact]
    public void ParseSearchTerm_UnprefixedAddress_GoesToPhraseSubstringPath()
    {
        var (tsQuery, phrases, _, _) =
            EmailFilterSql.ParseSearchTermForTsQuery("alice@example.com");

        Assert.True(string.IsNullOrEmpty(tsQuery));
        Assert.Equal(new[] { "alice@example.com" }, phrases);
    }

    [Fact]
    public void ParseSearchTerm_PlainWordAndDomain_SplitsAcrossTsQueryAndPhrase()
    {
        var (tsQuery, phrases, _, _) =
            EmailFilterSql.ParseSearchTermForTsQuery("invoice example.com");

        Assert.Equal("invoice:*", tsQuery);
        Assert.Equal(new[] { "example.com" }, phrases);
    }

    [Fact]
    public void ParseSearchTerm_FieldDomain_StillUsesFieldSearch()
    {
        var (tsQuery, phrases, fieldSearches, _) =
            EmailFilterSql.ParseSearchTermForTsQuery("to:example.com");

        Assert.True(string.IsNullOrEmpty(tsQuery));
        Assert.Empty(phrases);
        Assert.Equal(new[] { "example.com" }, fieldSearches["to"]);
    }

    [Fact]
    public void BuildPhraseTsQuery_DomainOrAddress_ReturnsNullForPositionFallback()
    {
        Assert.Null(EmailFilterSql.BuildPhraseTsQuery("example.com"));
        Assert.Null(EmailFilterSql.BuildPhraseTsQuery("alice@example.com"));
        Assert.Equal("invoice:*", EmailFilterSql.BuildPhraseTsQuery("invoice"));
    }

    [Fact]
    public void Build_UnprefixedDomain_UsesTrgmIndexedSubstringAcrossAddressFields()
    {
        var clause = EmailFilterSql.Build(
            searchTerm: "example.com",
            fromDate: null,
            toDate: null,
            accountId: null,
            folderName: null,
            isOutgoing: null,
            allowedAccountIds: null);

        Assert.False(clause.MatchesNothing);
        // ILIKE over the six-column concatenation, the expression the trigram GIN
        // index covers; POSITION cannot use an index.
        Assert.Contains("ILIKE", clause.WhereClause);
        Assert.Contains(@"COALESCE(""From"", '') || ' ' ||", clause.WhereClause);
        Assert.Contains(@"COALESCE(""To"", '') || ' ' ||", clause.WhereClause);
        Assert.Contains(@"COALESCE(""Cc"", '') || ' ' ||", clause.WhereClause);
        Assert.Contains(@"COALESCE(""Bcc"", '')", clause.WhereClause);
        Assert.DoesNotContain("to_tsquery", clause.WhereClause);
        Assert.DoesNotContain("POSITION(", clause.WhereClause);
        Assert.Contains(clause.Parameters, p => p.Value as string == "%example.com%");
    }

    [Fact]
    public void Build_UnprefixedDomain_EscapesLikeMetacharactersInPattern()
    {
        var clause = EmailFilterSql.Build(
            searchTerm: "a%b.com",
            fromDate: null,
            toDate: null,
            accountId: null,
            folderName: null,
            isOutgoing: null,
            allowedAccountIds: null);

        Assert.Contains(clause.Parameters, p => p.Value as string == "%a\\%b.com%");
    }

    [Fact]
    public void Build_FieldDomain_StillPositionsOnThatColumnOnly()
    {
        var clause = EmailFilterSql.Build(
            searchTerm: "from:example.com",
            fromDate: null,
            toDate: null,
            accountId: null,
            folderName: null,
            isOutgoing: null,
            allowedAccountIds: null);

        Assert.Contains(@"POSITION(LOWER(@param", clause.WhereClause);
        Assert.Contains(@"COALESCE(""From"", '')", clause.WhereClause);
        Assert.DoesNotContain(@"COALESCE(""To"", '')", clause.WhereClause);
        Assert.Contains(clause.Parameters, p => p.Value as string == "example.com");
    }
}
