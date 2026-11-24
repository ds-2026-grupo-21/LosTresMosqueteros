import { authGuard, permissionGuard } from '@abp/ng.core';
import { Routes } from '@angular/router';
export const APP_ROUTES: Routes = [
  {
    path: 'audit',
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'LosTresMosqueteros.Administration.Audit' },
    loadComponent: () => import('./audit/audit.component').then(c => c.AuditComponent),
  },
  {
    path: 'internal-products',
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'LosTresMosqueteros.Administration.Products' },
    loadComponent: () =>
      import('./internal-products/internal-products.component').then(c => c.InternalProductsComponent),
  },
  {
    path: 'integration-metrics',
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'LosTresMosqueteros.Administration.IntegrationMetrics' },
    loadComponent: () =>
      import('./integration-metrics/integration-metrics.component').then(c => c.IntegrationMetricsComponent),
  },
  {
    path: 'catalog',
    canActivate: [authGuard],
    loadComponent: () => import('./catalog/catalog.component').then(c => c.CatalogComponent),
  },
  {
    path: 'preferences',
    canActivate: [authGuard],
    loadComponent: () => import('./preferences/preferences.component').then(c => c.PreferencesComponent),
  },
  {
    path: 'pantry',
    canActivate: [authGuard],
    loadComponent: () => import('./pantry/pantry.component').then(c => c.PantryComponent),
  },
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./home/home.component').then(c => c.HomeComponent),
  },
  {
    path: 'account',
    loadChildren: () => import('@abp/ng.account').then(c => c.createRoutes()),
  },
  {
    path: 'identity',
    loadChildren: () => import('@abp/ng.identity').then(c => c.createRoutes()),
  },
  {
    path: 'setting-management',
    loadChildren: () => import('@abp/ng.setting-management').then(c => c.createRoutes()),
  },
];
