import { ListService, LocalizationPipe, PagedResultRequestDto } from '@abp/ng.core';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { AuditEntryService } from '@proxy/auditing/audit-entry.service';
import { AuditEntryDto, AuditResult, GetAuditEntriesInput } from '@proxy/auditing/models';
import { EMPTY, catchError } from 'rxjs';

type ViewState = 'loading' | 'error' | 'forbidden' | 'invalid-dates' | 'success';

@Component({
  selector: 'app-audit',
  imports: [DatePipe, FormsModule, LocalizationPipe],
  providers: [ListService],
  templateUrl: './audit.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuditComponent {
  readonly list = inject<ListService<PagedResultRequestDto>>(ListService);
  private readonly service = inject(AuditEntryService);
  private filters: Omit<GetAuditEntriesInput, keyof PagedResultRequestDto> = {};

  readonly fromDate = signal('');
  readonly toDate = signal('');

  readonly state = signal<ViewState>('loading');
  readonly entries = signal<AuditEntryDto[]>([]);
  readonly pageCount = signal(0);
  readonly invalidDates = computed(() => {
    const from = this.fromDate();
    const to = this.toDate();
    return !!from && !!to && from > to;
  });

  operation = '';
  result: AuditResult | undefined;
  readonly results = [AuditResult.Success, AuditResult.Failure, AuditResult.Unknown];

  constructor() {
    this.list.hookToQuery(({ skipCount, maxResultCount }) => {
      this.state.set('loading');
      return this.service.getList({ ...this.filters, skipCount, maxResultCount }, { skipHandleError: true }).pipe(
        catchError(error => {
          if (error?.status === 400) {
            this.state.set('invalid-dates');
          } else {
            this.state.set(error?.status === 403 ? 'forbidden' : 'error');
          }
          return EMPTY;
        }),
      );
    }).pipe(takeUntilDestroyed()).subscribe(result => {
      const pages = Math.ceil((result.totalCount ?? 0) / this.list.maxResultCount);
      const lastPage = Math.max(0, pages - 1);
      if (this.list.page > lastPage) {
        this.list.page = lastPage;
        return;
      }

      this.entries.set(result.items ?? []);
      this.pageCount.set(pages);
      this.state.set('success');
    });
  }

  applyFilters(): void {
    if (this.state() === 'loading' || this.invalidDates()) return;

    this.filters = {
      fromDate: this.fromDate() || undefined,
      toDate: this.toDate() || undefined,
      operation: this.operation.trim() || undefined,
      result: this.result,
    };
    this.state.set('loading');
    if (this.list.page === 0) {
      this.list.getWithoutPageReset();
    } else {
      this.list.page = 0;
    }
  }

  changePage(page: number): void {
    if (this.state() !== 'success' || page < 0 || page >= this.pageCount()) return;

    this.state.set('loading');
    this.list.page = page;
  }

  retry(): void {
    this.state.set('loading');
    this.list.getWithoutPageReset();
  }

  resultKey(result: AuditResult): string {
    return `::Audit:Result:${AuditResult[result] ?? 'Unknown'}`;
  }
}
