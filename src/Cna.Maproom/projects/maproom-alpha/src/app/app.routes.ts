import { isDevMode } from '@angular/core';
import { FixtureLayoutProvider } from './hot-seat/fixture-layout-provider';
import { LAYOUT_PROVIDER } from './hot-seat/layout-provider';
import { Routes } from '@angular/router';
export const routes: Routes = [
  { path: '', loadComponent: () => import('./workspace').then((m) => m.Workspace) },
  {
    path: 'connected',
    loadComponent: () => import('./connected-workspace').then((m) => m.ConnectedWorkspace),
  },
  {
    path: 'hot-seat',
    loadComponent: () => import('./hot-seat/hot-seat').then((m) => m.HotSeat),
  },
  ...(isDevMode()
    ? [
        { path: 'hex-lab', loadComponent: () => import('./hex-map/hex-lab').then((m) => m.HexLab) },
        {
          path: 'hot-seat-wells',
          data: { wellsPreview: true },
          providers: [{ provide: LAYOUT_PROVIDER, useClass: FixtureLayoutProvider }],
          loadComponent: () => import('./hot-seat/hot-seat').then((m) => m.HotSeat),
        },
      ]
    : []),
  { path: '**', redirectTo: '' },
];
