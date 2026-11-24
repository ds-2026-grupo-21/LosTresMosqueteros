import {
  AuthService,
  ConfigStateService,
  HttpErrorReporterService,
  LIST_QUERY_DEBOUNCE_TIME,
  PagedResultDto,
  PermissionService,
  RouteBasedCultureUrlService,
  RoutesService,
  authGuard,
} from '@abp/ng.core';
import { DatePipe } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { Router, provideRouter } from '@angular/router';
import { AuditEntryService } from '@proxy/auditing/audit-entry.service';
import { AuditEntryDto, AuditResult } from '@proxy/auditing/models';
import { Subject, of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { APP_ROUTES } from '../app.routes';
import { APP_ROUTE_PROVIDER } from '../route.provider';
import { AuditComponent } from './audit.component';

@Pipe({ name: 'abpLocalization' })
class TestLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return [key, ...params].join(' ');
  }
}

const entry: AuditEntryDto = {
  executionTime: '2026-11-22T01:00:00Z',
  operation: 'PantryAppService.CreateAsync',
  result: AuditResult.Success,
};

afterEach(() => TestBed.resetTestingModule());

describe('AuditComponent', () => {
  let fixture: ComponentFixture<AuditComponent>;
  let response: Subject<PagedResultDto<AuditEntryDto>>;
  let getList: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    response = new Subject();
    getList = vi.fn(() => response.asObservable());
    TestBed.configureTestingModule({
      imports: [AuditComponent],
      providers: [
        { provide: AuditEntryService, useValue: { getList } },
        { provide: LIST_QUERY_DEBOUNCE_TIME, useValue: 0 },
      ],
    });
    TestBed.overrideComponent(AuditComponent, {
      set: { imports: [TestLocalizationPipe, DatePipe, FormsModule] },
    });
    fixture = TestBed.createComponent(AuditComponent);
    fixture.detectChanges();
    await fixture.whenStable();
  });

  const view = () => fixture.nativeElement as HTMLElement;

  function showResult(totalCount = 1): void {
    response.next({ totalCount, items: totalCount ? [entry] : [] });
    fixture.detectChanges();
  }

  it('carga la primera página y muestra solo fecha, operación y resultado', () => {
    expect(view().textContent).toContain('::Audit:Loading');
    expect(getList).toHaveBeenCalledWith({ skipCount: 0, maxResultCount: 10 }, { skipHandleError: true });

    showResult();

    expect(view().querySelector('time')?.dateTime).toBe(entry.executionTime);
    expect(view().querySelector('time')?.textContent).toMatch(/Nov 22, 2026, 1:00:00\sAM/);
    const cells = Array.from(view().querySelectorAll('tbody td'));
    expect(cells).toHaveLength(3);
    expect(cells[1].textContent).toContain(entry.operation);
    expect(cells[2].textContent).toContain('::Audit:Result:Success');
  });

  it('muestra la lista vacía', () => {
    showResult(0);
    expect(view().textContent).toContain('::Audit:Empty');
    expect(view().querySelector('table')).toBeNull();
  });

  it('muestra el error y puede reintentar', () => {
    response.error({ status: 500 });
    fixture.detectChanges();
    expect(view().textContent).toContain('::Audit:Error');

    response = new Subject();
    view().querySelector<HTMLButtonElement>('button[type="button"]')!.click();
    showResult();
    expect(getList).toHaveBeenCalledTimes(2);
    expect(view().textContent).toContain(entry.operation);
  });

  it('explica el período inválido que devuelve la API y permite aplicar otro', () => {
    response.error({ status: 400 });
    fixture.detectChanges();

    expect(view().textContent).toContain('::Audit:InvalidDates');
    expect(view().querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(false);

    response = new Subject();
    view().querySelector('form')!.dispatchEvent(new Event('submit'));
    showResult();
    expect(view().textContent).not.toContain('::Audit:InvalidDates');
    expect(view().textContent).toContain(entry.operation);
  });

  it('oculta la tabla cuando la API rechaza el acceso', () => {
    response.error({ status: 403 });
    fixture.detectChanges();
    expect(view().textContent).toContain('::Audit:Forbidden');
    expect(view().querySelector('table')).toBeNull();
  });

  it('envía los filtros, conserva el resultado cero y vuelve a la primera página', () => {
    showResult(11);
    view().querySelectorAll<HTMLButtonElement>('nav button')[1].click();
    expect(getList).toHaveBeenLastCalledWith({ skipCount: 10, maxResultCount: 10 }, { skipHandleError: true });
    showResult(11);

    const type = (id: string, value: string) => {
      const input = view().querySelector<HTMLInputElement>(id)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    type('#audit-from', '2026-11-20');
    type('#audit-to', '2026-11-22');
    type('#audit-operation', ' Pantry ');
    const result = view().querySelector<HTMLSelectElement>('select')!;
    result.selectedIndex = 3;
    result.dispatchEvent(new Event('change'));
    view().querySelector('form')!.dispatchEvent(new Event('submit'));

    expect(getList).toHaveBeenLastCalledWith(
      { fromDate: '2026-11-20', toDate: '2026-11-22', operation: 'Pantry', result: AuditResult.Unknown, skipCount: 0, maxResultCount: 10 },
      { skipHandleError: true },
    );
  });

  it('no envía un rango inválido', () => {
    showResult();
    fixture.componentInstance.fromDate.set('2026-11-23');
    fixture.componentInstance.toDate.set('2026-11-22');
    fixture.detectChanges();

    expect(view().querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(true);
    expect(view().textContent).toContain('::Audit:InvalidDates');
    view().querySelector('form')!.dispatchEvent(new Event('submit'));
    expect(getList).toHaveBeenCalledTimes(1);
  });
});

it('exige el permiso de auditoría en la ruta y en el menú', async () => {
  const policy = 'LosTresMosqueteros.Administration.Audit';
  const addRoutes = vi.fn();
  const reportError = vi.fn();
  const getGrantedPolicy$ = vi.fn(() => of(false));
  const getList = vi.fn();
  TestBed.configureTestingModule({
    providers: [
      provideRouter(APP_ROUTES),
      APP_ROUTE_PROVIDER,
      { provide: authGuard, useValue: () => true },
      { provide: AuthService, useValue: { isAuthenticated: true } },
      { provide: RoutesService, useValue: { add: addRoutes } },
      { provide: PermissionService, useValue: { getGrantedPolicy$ } },
      { provide: ConfigStateService, useValue: { getAll$: () => of({ auth: { grantedPolicies: {} } }) } },
      { provide: RouteBasedCultureUrlService, useValue: {} },
      { provide: HttpErrorReporterService, useValue: { reportError } },
      { provide: AuditEntryService, useValue: { getList } },
    ],
  });

  expect(await TestBed.inject(Router).navigateByUrl('/audit')).toBe(false);
  expect(getGrantedPolicy$).toHaveBeenCalledWith(policy);
  expect(reportError).toHaveBeenCalledWith({ status: 403 });
  expect(getList).not.toHaveBeenCalled();
  expect(addRoutes).toHaveBeenCalledWith(expect.arrayContaining([
    expect.objectContaining({ path: '/audit', requiredPolicy: policy }),
  ]));
});
