using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace LosTresMosqueteros.Auditing;

public interface IAuditEntryAppService : IApplicationService
{
    Task<PagedResultDto<AuditEntryDto>> GetListAsync(GetAuditEntriesInput input);
}
