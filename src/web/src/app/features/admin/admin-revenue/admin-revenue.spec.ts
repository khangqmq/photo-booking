import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AdminRevenue } from './admin-revenue';

describe('AdminRevenue', () => {
  it('tải đơn hoàn thành theo ngày đã chọn và dẫn đến chi tiết', async () => {
    TestBed.configureTestingModule({
      imports: [AdminRevenue],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });

    const fixture = TestBed.createComponent(AdminRevenue);
    const http = TestBed.inject(HttpTestingController);
    const page: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne(request => request.url === '/api/admin/revenue').flush({
      totalRevenue: 500000, completedCount: 1, unpricedCount: 0,
      daily: [{ date: '2026-12-05', revenue: 500000, completedCount: 1, unpricedCount: 0 }],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    http.expectNone(request => request.url === '/api/admin/bookings');

    page.querySelector<HTMLButtonElement>('tbody button')!.click();
    fixture.detectChanges();
    TestBed.tick();
    const request = http.expectOne(entry => entry.url === '/api/admin/bookings');
    expect(request.request.params.get('from')).toBe('2026-12-05');
    expect(request.request.params.get('to')).toBe('2026-12-05');
    expect(request.request.params.get('status')).toBe('Completed');
    request.flush([{ id: 'unit-order', customerName: 'Nguyễn An', serviceName: 'Chân dung', startUtc: '2026-12-05T00:00:00Z' }]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.querySelector('a[href="/admin/bookings/unit-order"]')?.textContent).toContain('Nguyễn An');
    http.verify();
  });
});
