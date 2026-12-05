import { Routes } from '@angular/router';
import { BookingPage } from './features/booking/booking-page/booking-page';
import { Done } from './features/booking/done/done';
import { adminGuard } from './core/admin.guard';
import { loadCustomerProfile } from './core/customer-profile.resolver';
import { CustomerLayout } from './features/customer-layout/customer-layout';

const customerAuth = () => import('./features/account/customer-auth').then((m) => m.CustomerAuth);

const customerRoutes: Routes = [
  { path: '', component: BookingPage, title: 'Đặt lịch chụp hình' },
  {
    path: 'gallery',
    loadComponent: () => import('./features/gallery/gallery').then((m) => m.Gallery),
    title: 'Thư viện ảnh',
  },
  { path: 'done', component: Done, title: 'Đặt lịch thành công' },
  {
    path: 'profile',
    resolve: { profile: loadCustomerProfile },
    loadComponent: () => import('./features/account/customer-profile').then((m) => m.CustomerProfilePage),
    title: 'Thông tin cá nhân',
  },
  {
    path: 'profile/bookings/:id',
    resolve: { profile: loadCustomerProfile },
    loadComponent: () => import('./features/account/booking-detail').then((m) => m.BookingDetailPage),
    title: 'Chi tiết lịch chụp',
  },
  {
    path: 'manage/:token',
    loadComponent: () => import('./features/manage/manage').then((m) => m.Manage),
    title: 'Quản lý lịch chụp',
  },
];

export const routes: Routes = [
  { path: 'account/login', loadComponent: customerAuth, title: 'Đăng nhập khách hàng' },
  { path: 'account/register', loadComponent: customerAuth, data: { register: true }, title: 'Tạo tài khoản' },
  { path: '', component: CustomerLayout, children: customerRoutes },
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
