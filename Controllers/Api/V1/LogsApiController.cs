using MailArchiver.Attributes;
using MailArchiver.Controllers.Api;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MailArchiver.Controllers.Api.V1;

/// <summary>
/// Read access to the same access log entries the Logs page shows. Admin API keys only;
/// a missing or invalid key is rejected by the API key middleware with 401, a valid
/// non-admin key by <see cref="AdminOnlyAttribute"/> with 403. Reading the log does not
/// write an access log entry itself.
/// </summary>
[Route("api/v1/logs")]
[AdminOnly]
public class LogsApiController : ApiControllerBase
{
    private readonly MailArchiverDbContext _context;
    private readonly ApiOptions _options;

    public LogsApiController(MailArchiverDbContext context, IOptions<ApiOptions> options)
    {
        _context = context;
        _options = options.Value;
    }

    [HttpGet("")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(PagedResultDto<AccessLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<PagedResultDto<AccessLogDto>>> List(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? username,
        [FromQuery] string? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 0)
    {
        page = Math.Max(1, page);
        pageSize = pageSize <= 0 ? _options.DefaultPageSize : pageSize;
        pageSize = Math.Clamp(pageSize, 1, _options.MaxPageSize);
        var skip = (page - 1) * pageSize;

        var query = _context.AccessLogs.AsNoTracking().AsQueryable();

        if (from.HasValue)
        {
            var fromDate = from.Value.Date;
            query = query.Where(l => l.Timestamp >= fromDate);
        }

        if (to.HasValue)
        {
            var toDateEndOfDay = to.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(l => l.Timestamp <= toDateEndOfDay);
        }

        if (!string.IsNullOrWhiteSpace(username))
        {
            var user = username.Trim();
            query = query.Where(l => l.Username == user);
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            var typeName = type.Trim();
            if (!Enum.GetNames<AccessLogType>().Any(n => string.Equals(n, typeName, StringComparison.OrdinalIgnoreCase)))
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Bad Request",
                    detail: $"Unknown type value '{type}'.");
            }

            var parsed = Enum.Parse<AccessLogType>(typeName, ignoreCase: true);
            query = query.Where(l => l.Type == parsed);
        }

        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderByDescending(l => l.Timestamp)
            .ThenByDescending(l => l.Id)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync();

        var accountIds = rows
            .Where(l => l.MailAccountId.HasValue)
            .Select(l => l.MailAccountId!.Value)
            .Distinct()
            .ToList();

        var accountNames = accountIds.Count == 0
            ? new Dictionary<int, string>()
            : await _context.MailAccounts
                .Where(a => accountIds.Contains(a.Id))
                .Select(a => new { a.Id, a.Name })
                .ToDictionaryAsync(a => a.Id, a => a.Name);

        var items = rows
            .Select(l => AccessLogDto.FromEntity(
                l,
                l.MailAccountId.HasValue && accountNames.TryGetValue(l.MailAccountId.Value, out var name)
                    ? name
                    : null))
            .ToList();

        return Ok(new PagedResultDto<AccessLogDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalItems = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        });
    }
}
