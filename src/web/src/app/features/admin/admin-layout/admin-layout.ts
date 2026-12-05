import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../../core/auth.service';

@Component({
  selector: 'app-admin-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.css',
})
export class AdminLayout {
  auth = inject(AuthService);
  private router = inject(Router);

  links = [
    { path: '/admin/bookings', label: 'Đơn đặt lịch' },
    { path: '/admin/revenue', label: 'Doanh thu' },
    { path: '/admin/services', label: 'Gói chụp' },
    { path: '/admin/gallery', label: 'Thư viện ảnh' },
    { path: '/admin/working-hours', label: 'Giờ làm việc' },
    { path: '/admin/time-off', label: 'Ngày nghỉ' },
  ];

  logout() {
    this.auth.logout().subscribe({
      next: () => this.router.navigate(['/admin/login']),
      error: () => this.router.navigate(['/admin/login']),
    });
  }
}
