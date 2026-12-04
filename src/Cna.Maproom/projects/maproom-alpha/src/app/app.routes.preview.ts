import { Routes } from '@angular/router';
import { HotSeat } from './hot-seat/hot-seat';

export const routes: Routes = [
  { path: 'hot-seat', component: HotSeat, data: { localPreview: true } },
  { path: '**', redirectTo: 'hot-seat' },
];
