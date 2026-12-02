import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AdminBookingDetailPage } from './admin-booking-detail';

describe('AdminBookingDetailPage', () => {
  const detail = {
    booking: {
      id: 'booking-1', version: 'version-1', status: 'Completed', serviceName: 'Chân dung',
      startUtc: '2026-12-07T16:00:00Z', endUtc: '2026-12-07T17:00:00Z',
    },
    studioNote: 'Ghi chú',
    pricing: {
      actualEndUtc: '2026-12-07T17:10:00Z', overtimeMinutes: 10, overtimeBlocks: 1, overtimeFee: 50000,
      basePrice: 500000, makeupFee: null, overtimePer10Minutes: 50000, total: 550000,
    },
  };

  async function load(response: object) {
    await TestBed.configureTestingModule({
      imports: [AdminBookingDetailPage],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ id: 'booking-1' })) } },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(AdminBookingDetailPage);
    const http = TestBed.inject(HttpTestingController);
    const page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/admin/bookings/booking-1').flush(response);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, http, page };
  }

  it('chỉ mở ô giờ kết thúc sau khi admin hoàn thành đơn', async () => {
    const confirmed = {
      ...detail,
      booking: { ...detail.booking, status: 'Confirmed' },
      pricing: { ...detail.pricing, actualEndUtc: null },
    };
    const { fixture, http, page } = await load(confirmed);
    expect(page.querySelector('#actual-end')).toBeNull();
    fixture.componentInstance.form.controls.studioNote.setValue('Ghi chú đang sửa');

    page.querySelector<HTMLButtonElement>('#complete-booking')!.click();
    const request = http.expectOne('/api/admin/bookings/booking-1/complete');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ version: 'version-1' });
    request.flush({ ...detail.booking, version: 'version-2' });
    fixture.detectChanges();

    expect(page.querySelector('#actual-end')).not.toBeNull();
    expect(fixture.componentInstance.form.controls.studioNote.value).toBe('Ghi chú đang sửa');
    http.verify();
  });

  it('đổi giờ kết thúc giữa giờ Việt Nam và UTC khi chỉnh một lịch chụp qua nửa đêm', async () => {
    const { http, page } = await load(detail);

    const input = page.querySelector<HTMLInputElement>('#actual-end')!;
    expect(input.type).toBe('datetime-local');
    expect(input.value).toBe('2026-12-08T00:10');
    input.value = '2026-12-08T00:11';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();

    const request = http.expectOne('/api/admin/bookings/booking-1');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body.actualEndUtc).toBe('2026-12-07T17:11:00.000Z');
    request.flush(detail);
    http.verify();
  });
});
