using System;
using System.Linq;
using System.Threading.Tasks;
using LosTresMosqueteros.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AuditLogging;

namespace LosTresMosqueteros.Auditing;

[Authorize(LosTresMosqueterosPermissions.Administration.Audit)]
public class AuditEntryAppService(IAuditLogRepository auditLogs)
    : LosTresMosqueterosAppService, IAuditEntryAppService
{
    public async Task<PagedResultDto<AuditEntryDto>> GetListAsync(GetAuditEntriesInput input)
    {
        var query = from log in await auditLogs.GetQueryableAsync()
                    from action in log.Actions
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

        if (input.FromDate is { } fromDate)
        {
            var from = fromDate.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.ExecutionTime >= from);
        }

        if (input.ToDate is { } toDate)
        {
            var to = toDate.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(x => x.ExecutionTime <= to);
        }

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
            ExecutionTime = x.ExecutionTime,
            Operation = string.IsNullOrEmpty(x.ServiceName)
                ? x.MethodName ?? string.Empty
                : x.ServiceName[(x.ServiceName.LastIndexOf('.') + 1)..] +
                    (string.IsNullOrEmpty(x.MethodName) ? string.Empty : "." + x.MethodName),
            Result = x.Result
        }).ToList());
    }
}
