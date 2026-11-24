import type { PagedResultRequestDto } from '@abp/ng.core';

export enum AuditResult {
  Unknown = 0,
  Success = 1,
  Failure = 2,
}

export interface AuditEntryDto {
  executionTime: string;
  operation: string;
  result: AuditResult;
}

export interface GetAuditEntriesInput extends PagedResultRequestDto {
  fromDate?: string;
  toDate?: string;
  operation?: string;
  result?: AuditResult;
}
