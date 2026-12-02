import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { CustomerProfilePage } from './customer-profile';

describe('CustomerProfilePage', () => {
  it('hiển thị liên kết chi tiết và lưu thay đổi hồ sơ sau khi lấy CSRF', async () => {
    const profile = { name: 'Nguyễn An', phone: '0912345678', email: 'an@example.com' };
    await TestBed.configureTestingModule({
      imports: [CustomerProfilePage],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { profile } } } },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(CustomerProfilePage);
    const http = TestBed.inject(HttpTestingController);
    const page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/customer/bookings').flush([{
      id: 'booking-1', serviceName: 'Chân dung', startUtc: '2026-12-07T02:00:00Z', status: 'Pending',
    }]);
    await fixture.whenStable();
    fixture.detectChanges();

    const booking = page.querySelector('a[href="/profile/bookings/booking-1"]');
    expect(booking?.textContent).toContain('Chân dung');
    expect(booking?.textContent).toContain('07/12/2026 09:00');

    fixture.componentInstance.form.controls.name.setValue('Nguyễn Bình');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http.expectOne('/api/auth/csrf').flush({ token: 'csrf' });
    const request = http.expectOne('/api/customer/profile');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body.name).toBe('Nguyễn Bình');
    request.flush({ ...profile, name: 'Nguyễn Bình' });
    fixture.detectChanges();
    expect(page.querySelector('[role="status"]')?.textContent).toContain('Đã lưu');
    http.verify();
  });
});
