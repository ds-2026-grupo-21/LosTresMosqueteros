import { RoutesService, eLayoutType } from '@abp/ng.core';
import { eThemeSharedRouteNames } from '@abp/ng.theme.shared';
import { inject, provideAppInitializer } from '@angular/core';
export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    configureRoutes();
  }),
];
function configureRoutes() {
  const routes = inject(RoutesService);
  routes.add([
      {
        path: '/internal-products',
        name: '::Menu:InternalProducts',
        parentName: eThemeSharedRouteNames.Administration,
        iconClass: 'fas fa-boxes-stacked',
        order: 9,
        layout: eLayoutType.application,
        requiredPolicy: 'LosTresMosqueteros.Administration.Products',
      },
      {
        path: '/integration-metrics',
        name: '::Menu:IntegrationMetrics',
        parentName: eThemeSharedRouteNames.Administration,
        iconClass: 'fas fa-chart-line',
        order: 10,
        layout: eLayoutType.application,
        requiredPolicy: 'LosTresMosqueteros.Administration.IntegrationMetrics',
      },
      {
        path: '/audit',
        name: '::Menu:Audit',
        parentName: eThemeSharedRouteNames.Administration,
        iconClass: 'fas fa-clipboard-list',
        order: 11,
        layout: eLayoutType.application,
        requiredPolicy: 'LosTresMosqueteros.Administration.Audit',
      },
      {
        path: '/catalog',
        name: '::Catalog:Title',
        iconClass: 'fas fa-search',
        order: 4,
        layout: eLayoutType.application,
      },
      {
        path: '/preferences',
        name: '::Preferences:Title',
        iconClass: 'fas fa-sliders',
        order: 3,
        layout: eLayoutType.application,
      },
      {
        path: '/pantry',
        name: '::Menu:Pantry',
        iconClass: 'fas fa-box-open',
        order: 2,
        layout: eLayoutType.application,
      },
      {
        path: '/',
        name: '::Menu:Home',
        iconClass: 'fas fa-home',
        order: 1,
        layout: eLayoutType.application,
      },
  ]);
}
