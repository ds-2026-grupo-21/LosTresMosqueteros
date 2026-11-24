import { ListService, LocalizationPipe, PagedAndSortedResultRequestDto } from '@abp/ng.core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ProductoDto, ProductoService } from '@proxy/productos';
import { EMPTY, catchError } from 'rxjs';

type ListState = 'loading' | 'error' | 'success';

@Component({
  selector: 'app-internal-products',
  imports: [LocalizationPipe],
  providers: [ListService],
  templateUrl: './internal-products.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InternalProductsComponent {
  readonly list = inject<ListService<PagedAndSortedResultRequestDto>>(ListService);
  private readonly products = inject(ProductoService);

  readonly state = signal<ListState>('loading');
  readonly items = signal<ProductoDto[]>([]);
  readonly totalCount = signal(0);
  readonly pageCount = computed(() => Math.ceil(this.totalCount() / this.list.maxResultCount));

  constructor() {
    this.list.hookToQuery(query => {
      this.state.set('loading');
      return this.products.getList({ ...query, sorting: 'CodigoBarras' }, { skipHandleError: true }).pipe(
        catchError(() => {
          this.state.set('error');
          return EMPTY;
        }),
      );
    }).pipe(takeUntilDestroyed()).subscribe(result => {
      const total = result.totalCount ?? 0;
      const lastPage = Math.max(0, Math.ceil(total / this.list.maxResultCount) - 1);
      if (this.list.page > lastPage) {
        this.list.page = lastPage;
        return;
      }

      this.items.set(result.items ?? []);
      this.totalCount.set(total);
      this.state.set('success');
    });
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
}
