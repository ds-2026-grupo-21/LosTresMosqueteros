using System;
using System.Linq;
using System.Threading.Tasks;
using LosTresMosqueteros.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AuditLogging;
using Volo.Abp.Validation;

namespace LosTresMosqueteros.Auditing;

[Authorize(LosTresMosqueterosPermissions.Administration.Audit)]
public class AuditEntryAppService(IAuditLogRepository auditLogs)
    : LosTresMosqueterosAppService, IAuditEntryAppService
{
    private const int DefaultDays = 7;
    private const int MaxDays = 90;

    public async Task<PagedResultDto<AuditEntryDto>> GetListAsync(GetAuditEntriesInput input)
    {
        var today = DateOnly.FromDateTime(Clock.Now.ToUniversalTime());
        var toDate = input.ToDate ?? today;
        var fromDate = input.FromDate ?? toDate.AddDays(-Math.Min(DefaultDays - 1, toDate.DayNumber));
        if (toDate.DayNumber - fromDate.DayNumber is < 0 or >= MaxDays)
        {
            throw new AbpValidationException(L["Audit:InvalidDates"]);
        }

        var rangeStart = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var rangeEnd = toDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        var storedInUtc = Clock.Kind == DateTimeKind.Utc;
        if (!storedInUtc)
        {
            rangeStart = rangeStart.ToLocalTime();
            rangeEnd = rangeEnd.ToLocalTime();
        }

        var query = from log in await auditLogs.GetQueryableAsync()
                    from action in log.Actions
                    where action.ExecutionTime >= rangeStart && action.ExecutionTime <= rangeEnd
                    select new
                    {
                        action.Id,
                        action.ExecutionTime,
                        action.ServiceName,
                        action.MethodName,
                        Result = (log.Exceptions != null && log.Exceptions != "") || log.HttpStatusCode >= 400
                            ? AuditResult.Failure
                            : log.HttpStatusCode.HasValue
                                ? AuditResult.Success
                                : AuditResult.Unknown
                    };


        if (input.Operation?.Trim() is { Length: > 0 } operation)
        {
            var term = operation.ToUpperInvariant();
            query = query.Where(x => (x.ServiceName + "." + x.MethodName).ToUpper().Contains(term));
        }

        if (input.Result is { } result)
        {
            query = query.Where(x => x.Result == result);
        }

        var total = await AsyncExecuter.LongCountAsync(query);
        var page = await AsyncExecuter.ToListAsync(query
            .OrderByDescending(x => x.ExecutionTime)
            .ThenByDescending(x => x.Id)
            .Skip(input.SkipCount)
            .Take(input.MaxResultCount)
            .Select(x => new { x.ExecutionTime, x.ServiceName, x.MethodName, x.Result }));

        return new PagedResultDto<AuditEntryDto>(total, page.Select(x => new AuditEntryDto
        {
            ExecutionTime = DateTime.SpecifyKind(x.ExecutionTime,
                storedInUtc ? DateTimeKind.Utc : DateTimeKind.Local).ToUniversalTime(),
            Operation = string.IsNullOrEmpty(x.ServiceName)
                ? x.MethodName ?? string.Empty
                : x.ServiceName[(x.ServiceName.LastIndexOf('.') + 1)..] +
                    (string.IsNullOrEmpty(x.MethodName) ? string.Empty : "." + x.MethodName),
            Result = x.Result
        }).ToList());
    }
}
