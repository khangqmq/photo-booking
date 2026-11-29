import { Routes } from '@angular/router';
import { AdminLayout } from './admin-layout/admin-layout';

export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminLayout,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'bookings' },
      {
        path: 'bookings',
        loadComponent: () => import('./dashboard/dashboard').then((m) => m.Dashboard),
        title: 'Đơn đặt lịch',
      },
      {
        path: 'services',
        loadComponent: () =>
          import('./admin-services/admin-services').then((m) => m.AdminServices),
        title: 'Gói chụp',
      },
      {
        path: 'working-hours',
        loadComponent: () =>
          import('./working-hours/working-hours').then((m) => m.WorkingHours),
        title: 'Giờ làm việc',
      },
      {
        path: 'time-off',
        loadComponent: () => import('./time-off/time-off').then((m) => m.TimeOff),
        title: 'Ngày nghỉ',
      },
    ],
  },
];