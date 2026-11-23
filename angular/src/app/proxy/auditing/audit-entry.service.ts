import { PagedResultDto, Rest, RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import type { AuditEntryDto, GetAuditEntriesInput } from './models';

@Injectable({ providedIn: 'root' })
export class AuditEntryService {
  private readonly restService = inject(RestService);

  getList(input: GetAuditEntriesInput, config?: Partial<Rest.Config>) {
    return this.restService.request<unknown, PagedResultDto<AuditEntryDto>>(
      { method: 'GET', url: '/api/app/audit-entry', params: { ...input } },
      { apiName: 'Default', ...config },
    );
  }
}
