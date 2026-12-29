using System.Reflection;
using MailArchiver.Attributes;
using MailArchiver.Controllers.Api.V1;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace MailArchiver.Tests.Api;

/// <summary>
/// Covers the admin-only access log endpoint: filtering, pagination, the resolved mailbox
/// name and the deletion reason field. The AdminOnly attribute is checked by reflection;
/// its behavior is covered by <see cref="Monitoring.AdminOnlyAttributeTests"/>.
/// </summary>
public class LogsApiControllerTests
{
    private sealed class SqliteDb : IDisposable
    {
        private readonly SqliteConnection _connection;
        public MailArchiverDbContext Context { get; }

        public SqliteDb()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            var options = new DbContextOptionsBuilder<MailArchiverDbContext>()
                .UseSqlite(_connection)
                .ConfigureWarnings(w => w.Ignore(
                    Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning))
                .Options;
            Context = new MailArchiverDbContext(options);
            Context.Database.EnsureCreated();
        }

        public void Dispose()
        {
            Context.Dispose();
            _connection.Dispose();
        }
    }

    private static LogsApiController CreateController(MailArchiverDbContext context, ApiOptions? options = null)
    {
        var controller = new LogsApiController(context, Options.Create(options ?? new ApiOptions()))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        return controller;
    }

    private static MailAccount AddAccount(MailArchiverDbContext context, string name)
    {
        var account = new MailAccount
        {
            Name = name,
            EmailAddress = $"{name.ToLowerInvariant()}@example.com"
        };
        context.MailAccounts.Add(account);
        context.SaveChanges();
        return account;
    }

    [Fact]
    public async Task List_ReturnsNewestFirstWithMailboxNameAndDeletionReason()
    {
        using var db = new SqliteDb();
        var account = AddAccount(db.Context, "Archive");
        var now = DateTime.UtcNow;
        db.Context.AccessLogs.AddRange(
            new AccessLog
            {
                Username = "alice",
                Type = AccessLogType.Open,
                Timestamp = now.AddMinutes(-10),
                EmailId = 1,
                EmailSubject = "Old",
                EmailFrom = "a@example.com",
                MailAccountId = account.Id
            },
            new AccessLog
            {
                Username = "alice",
                Type = AccessLogType.Deletion,
                Timestamp = now,
                EmailId = 2,
                EmailSubject = "New",
                EmailFrom = "b@example.com",
                MailAccountId = account.Id,
                DeletionReason = "DSGVO-Löschantrag"
            },
            new AccessLog
            {
                Username = "admin",
                Type = AccessLogType.Login,
                Timestamp = now.AddMinutes(-5),
                MailAccountId = 999
            });
        db.Context.SaveChanges();

        var result = await CreateController(db.Context).List(null, null, null, null);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResultDto<AccessLogDto>>(ok.Value);
        Assert.Equal(3, page.TotalItems);
        Assert.Equal(3, page.Items.Count);
        Assert.Equal(AccessLogType.Deletion.ToString(), page.Items[0].Type);
        Assert.Equal("DSGVO-Löschantrag", page.Items[0].DeletionReason);
        Assert.Equal("Archive", page.Items[0].MailAccountName);
        Assert.Equal(account.Id, page.Items[0].MailAccountId);
        Assert.Null(page.Items.Single(i => i.Username == "admin").MailAccountName);
    }

    [Fact]
    public async Task List_FiltersByUsernameTypeAndDateRange()
    {
        using var db = new SqliteDb();
        var account = AddAccount(db.Context, "Archive");
        var today = DateTime.UtcNow.Date;
        db.Context.AccessLogs.AddRange(
            new AccessLog
            {
                Username = "alice",
                Type = AccessLogType.Deletion,
                Timestamp = today.AddHours(9),
                MailAccountId = account.Id,
                DeletionReason = "reason"
            },
            new AccessLog
            {
                Username = "bob",
                Type = AccessLogType.Deletion,
                Timestamp = today.AddHours(10),
                MailAccountId = account.Id
            },
            new AccessLog
            {
                Username = "alice",
                Type = AccessLogType.Open,
                Timestamp = today.AddHours(11),
                MailAccountId = account.Id
            },
            new AccessLog
            {
                Username = "alice",
                Type = AccessLogType.Deletion,
                Timestamp = today.AddDays(-5),
                MailAccountId = account.Id
            });
        db.Context.SaveChanges();

        var result = await CreateController(db.Context).List(
            from: today, to: today, username: "alice", type: "deletion");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResultDto<AccessLogDto>>(ok.Value);
        Assert.Equal(1, page.TotalItems);
        Assert.Equal("alice", page.Items[0].Username);
        Assert.Equal("Deletion", page.Items[0].Type);
        Assert.Equal(today.AddHours(9), page.Items[0].Timestamp);
    }

    [Fact]
    public async Task List_UnknownType_Returns400Problem()
    {
        using var db = new SqliteDb();

        var result = await CreateController(db.Context).List(null, null, null, "nonsense");

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        var details = Assert.IsType<ProblemDetails>(problem.Value);
        Assert.Contains("nonsense", details.Detail);
    }

    [Fact]
    public async Task List_ClampsPageSizeAndUsesConfiguredDefault()
    {
        using var db = new SqliteDb();
        for (var i = 0; i < 3; i++)
        {
            db.Context.AccessLogs.Add(new AccessLog
            {
                Username = "alice",
                Type = AccessLogType.Login,
                Timestamp = DateTime.UtcNow.AddMinutes(-i)
            });
        }
        db.Context.SaveChanges();

        var options = new ApiOptions { DefaultPageSize = 2, MaxPageSize = 2 };

        var defaultResult = await CreateController(db.Context, options).List(null, null, null, null, page: 1);
        var defaultPage = Assert.IsType<PagedResultDto<AccessLogDto>>(
            Assert.IsType<OkObjectResult>(defaultResult.Result).Value);
        Assert.Equal(2, defaultPage.PageSize);
        Assert.Equal(2, defaultPage.TotalPages);
        Assert.Equal(2, defaultPage.Items.Count);

        var clampedResult = await CreateController(db.Context, options).List(null, null, null, null, page: 1, pageSize: 99);
        var clampedPage = Assert.IsType<PagedResultDto<AccessLogDto>>(
            Assert.IsType<OkObjectResult>(clampedResult.Result).Value);
        Assert.Equal(2, clampedPage.PageSize);

        var secondPageResult = await CreateController(db.Context, options).List(null, null, null, null, page: 2);
        var secondPage = Assert.IsType<PagedResultDto<AccessLogDto>>(
            Assert.IsType<OkObjectResult>(secondPageResult.Result).Value);
        Assert.Single(secondPage.Items);
    }

    [Fact]
    public void Controller_RequiresAdminOnly()
    {
        var attribute = typeof(LogsApiController)
            .GetCustomAttribute<AdminOnlyAttribute>(inherit: false);
        Assert.NotNull(attribute);
    }
}
