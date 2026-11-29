import { Routes } from '@angular/router';
import { BookingPage } from './features/booking/booking-page/booking-page';
import { Done } from './features/booking/done/done';
import { adminGuard } from './core/admin.guard';

export const routes: Routes = [
  { path: '', component: BookingPage, title: 'Đặt lịch chụp hình' },
  { path: 'done', component: Done, title: 'Đặt lịch thành công' },
  {
    path: 'manage/:token',
    loadComponent: () => import('./features/manage/manage').then((m) => m.Manage),
    title: 'Quản lý lịch chụp',
  },
  {
    path: 'admin/login',
    loadComponent: () => import('./features/admin/login/login').then((m) => m.Login),
    title: 'Đăng nhập quản trị',
  },
  {
    path: 'admin',
    canActivate: [adminGuard],
    loadChildren: () => import('./features/admin/admin.routes').then((m) => m.ADMIN_ROUTES),
  },
  { path: '**', redirectTo: '' },
];