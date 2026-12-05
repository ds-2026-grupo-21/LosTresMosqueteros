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
import { Pipe, PipeTransform } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { ProductoDto, ProductoService } from '@proxy/productos';
import { Subject, of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { APP_ROUTES } from '../app.routes';
import { APP_ROUTE_PROVIDER } from '../route.provider';
import { InternalProductsComponent } from './internal-products.component';

@Pipe({ name: 'abpLocalization' })
class TestLocalizationPipe implements PipeTransform {
  transform(key: string, ...params: string[]): string {
    return [key, ...params].join(' ');
  }
}

const yerba: ProductoDto = {
  id: 'p1',
  codigoBarras: '7790000000001',
  nombre: 'Yerba mate',
  marca: 'Marca de prueba',
  ingredientes: 'Yerba mate',
  alergenos: 'Sin datos de alérgenos',
  nutriScore: 'A',
  grupoNova: 1,
};

afterEach(() => TestBed.resetTestingModule());

describe('InternalProductsComponent', () => {
  let fixture: ComponentFixture<InternalProductsComponent>;
  let response: Subject<PagedResultDto<ProductoDto>>;
  let getList: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    response = new Subject<PagedResultDto<ProductoDto>>();
    getList = vi.fn(() => response.asObservable());
    TestBed.configureTestingModule({
      imports: [InternalProductsComponent],
      providers: [
        { provide: ProductoService, useValue: { getList } },
        { provide: LIST_QUERY_DEBOUNCE_TIME, useValue: 0 },
      ],
    });
    TestBed.overrideComponent(InternalProductsComponent, {
      set: { imports: [TestLocalizationPipe] },
    });
    fixture = TestBed.createComponent(InternalProductsComponent);
    fixture.detectChanges();
  });

  const text = () => (fixture.nativeElement as HTMLElement).textContent;
  const buttons = () =>
    (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('nav button');

  it('muestra el estado de carga y pide la primera página ordenada por código', () => {
    expect(text()).toContain('::InternalProducts:Loading');
    expect(getList).toHaveBeenCalledWith(
      expect.objectContaining({ sorting: 'CodigoBarras', skipCount: 0, maxResultCount: 10 }),
      { skipHandleError: true },
    );
  });

  it('muestra una lista vacía si todavía no hay productos guardados', () => {
    response.next({ totalCount: 0, items: [] });
    fixture.detectChanges();

    expect(text()).toContain('::InternalProducts:Empty');
    expect((fixture.nativeElement as HTMLElement).querySelector('table')).toBeNull();
  });

  it('muestra los datos internos y señala los campos faltantes', () => {
    response.next({ totalCount: 1, items: [yerba] });
    fixture.detectChanges();

    expect(text()).toContain('Yerba mate');
    expect(text()).toContain('7790000000001');
    expect(text()).toContain('Marca de prueba');
    expect(text()).toContain('Sin datos de alérgenos');
    expect(text()).toContain('::Catalog:Unavailable');
    expect(fixture.nativeElement.querySelector('details').textContent).toContain('::Catalog:NoImage');
  });

  it('permite avanzar y volver sin consultar más allá de la última página', () => {
    response.next({ totalCount: 11, items: [yerba] });
    fixture.detectChanges();
    expect(buttons()[0].disabled).toBe(true);

    buttons()[1].click();
    expect(getList).toHaveBeenLastCalledWith(
      expect.objectContaining({ skipCount: 10, maxResultCount: 10 }),
      { skipHandleError: true },
    );
    response.next({ totalCount: 11, items: [{ ...yerba, id: 'p2', nombre: 'Arroz' }] });
    fixture.detectChanges();
    expect(text()).toContain('Arroz');
    expect(text()).toContain('::InternalProducts:Page 2 2');
    expect(buttons()[1].disabled).toBe(true);

    buttons()[0].click();
    expect(getList).toHaveBeenLastCalledWith(expect.objectContaining({ skipCount: 0 }), {
      skipHandleError: true,
    });
  });

  it('muestra un error y permite reintentar la consulta', () => {
    response.error(new Error('Sin conexión'));
    fixture.detectChanges();
    expect(text()).toContain('::InternalProducts:Error');

    response = new Subject<PagedResultDto<ProductoDto>>();
    (fixture.nativeElement as HTMLElement).querySelector('button')!.click();
    response.next({ totalCount: 1, items: [yerba] });
    fixture.detectChanges();

    expect(getList).toHaveBeenCalledTimes(2);
    expect(text()).toContain('Yerba mate');
  });
});

it('protege el menú y bloquea la ruta para un usuario autenticado sin el permiso', async () => {
  const policy = 'LosTresMosqueteros.Administration.Products';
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
      { provide: ProductoService, useValue: { getList } },
    ],
  });

  const router = TestBed.inject(Router);
  expect(await router.navigateByUrl('/internal-products')).toBe(false);
  expect(getGrantedPolicy$).toHaveBeenCalledWith(policy);
  expect(reportError).toHaveBeenCalledWith({ status: 403 });
  expect(getList).not.toHaveBeenCalled();
  expect(addRoutes).toHaveBeenCalledWith(expect.arrayContaining([
    expect.objectContaining({ path: '/internal-products', requiredPolicy: policy }),
  ]));
});
