
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';

import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';

import { provideRouter, Router } from '@angular/router';
import { CustomerForm } from './customer-form';
import { BookingState } from '../../../core/booking.state';

@Component({
  template: '',
})
class DummyPage {}

describe('CustomerForm', () => {
  let fixture: ComponentFixture<CustomerForm>;
  let http: HttpTestingController;
  let state: BookingState;
  let router: Router;

  const testCaptchaToken = 'test-pass-token';

  const el = () => fixture.nativeElement as HTMLElement;

  // Nhập dữ liệu vào input.
  function type(selector: string, value: string) {
    const input = el().querySelector(selector) as HTMLInputElement;

    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  // Điền dữ liệu khách hàng hợp lệ.
  function fillValid() {
    type('#name', 'Nguyễn Văn A');
    type('#phone', '0901234567');
  }

  // Giả lập CAPTCHA đã xác minh thành công.
  function completeCaptcha() {
    fixture.componentInstance.turnstileToken.set(testCaptchaToken);
    fixture.detectChanges();
  }

  // Đợi Angular cập nhật giao diện.
  async function settle() {
    for (let i = 0; i < 5; i++) {
      await new Promise<void>((resolve) => setTimeout(resolve));
      fixture.detectChanges();
    }
  }

  // Nhấn nút Đặt lịch.
  async function submit() {
    const button = el().querySelector(
      'button[type=submit]'
    ) as HTMLButtonElement;

    button.click();

    await settle();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CustomerForm],

      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),

        provideRouter([
          {
            path: 'done',
            component: DummyPage,
          },
        ]),
      ],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    state = TestBed.inject(BookingState);
    router = TestBed.inject(Router);

    // Thiết lập dịch vụ và slot được chọn.
    state.service.set({
      id: 1,
      name: 'Chân dung',
      description: '',
      durationMinutes: 60,
      price: 500000,
    });

    state.date.set('2026-12-07');
    state.slot.set('2026-12-07T03:00:00Z');

    fixture = TestBed.createComponent(CustomerForm);
    fixture.componentRef.setInput('email', 'a@example.com');
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/bookings/quote?serviceId=1').flush({
      basePrice: 500000, makeupFee: 120000, overtimePer10Minutes: 50000, loyaltyDiscount: 50000, turnstileRequired: true,
    });
    await settle();

    // Mặc định cho CAPTCHA hợp lệ để test
    // các chức năng form không liên quan đến CAPTCHA.
    completeCaptcha();
  });

  // TEST 1
  it('khóa nút Đặt lịch khi chưa chọn giờ', () => {
    state.slot.set(null);
    fixture.detectChanges();

    const button = el().querySelector(
      'button[type=submit]'
    ) as HTMLButtonElement;

    expect(button.disabled).toBe(true);
  });

  // TEST 2 - CAPTCHA
  it('báo cần xác minh CAPTCHA khi bấm Đặt lịch', async () => {
    fillValid();
    fixture.componentInstance.turnstileToken.set('');
    fixture.detectChanges();

    await submit();

    http.expectNone('/api/bookings');
    expect(el().querySelector('[role=alert]')?.textContent).toContain('CAPTCHA');
  });

  // TEST 3
  it('form trống: không gọi API và hiện thông báo lỗi', async () => {
    await submit();

    http.expectNone('/api/bookings');

    const text = el().textContent ?? '';

    expect(text).toContain('Vui lòng nhập họ tên');
    expect(text).toContain('Số điện thoại chưa hợp lệ');
  });

  // TEST 4
  it('số điện thoại sai thì không gửi', async () => {
    fillValid();

    type('#phone', '12345');

    await submit();

    http.expectNone('/api/bookings');

    expect(el().textContent).toContain(
      'Số điện thoại chưa hợp lệ'
    );
  });

  // TEST 5
  it('dữ liệu hợp lệ: gửi đúng nội dung và chuyển sang trang /done', async () => {
    fillValid();
    el().querySelector<HTMLInputElement>('#booking-makeup')!.click();
    fixture.detectChanges();
    expect(el().textContent).toContain('Giảm 10% lần đặt thứ tư');

    await submit();

    http.expectOne('/api/auth/csrf').flush({ token: 'csrf' });
    const req = http.expectOne('/api/bookings');

    expect(req.request.method).toBe('POST');

    expect(req.request.body.serviceId).toBe(1);

    expect(req.request.body.startUtc).toBe(
      '2026-12-07T03:00:00Z'
    );

    expect(req.request.body.customerEmail).toBeUndefined();

    expect(req.request.body.note).toBeNull();
    expect(req.request.body.makeup).toBe(true);
    expect(req.request.body.expectedTotal).toBe(570000);
    expect(req.request.body.expectedOvertimePer10Minutes).toBe(50000);

    // Kiểm tra CAPTCHA token thực sự được gửi đến API.
    expect(req.request.body.turnstileToken).toBe(
      testCaptchaToken
    );

    req.flush({
      id: 'abc',
      serviceName: 'Chân dung',
      startUtc: '2026-12-07T03:00:00Z',
      endUtc: '2026-12-07T04:00:00Z',
      status: 'Pending',
      customerName: 'Nguyễn Văn A',
      customerEmail: 'a@example.com',
    });

    await settle();

    expect(state.confirmed()?.id).toBe('abc');
    expect(router.url).toBe('/done');
  });

  // TEST 6
  it('409: báo giờ đã bị người khác đặt và bỏ giờ đã chọn', async () => {
    fillValid();

    await submit();

    http.expectOne('/api/auth/csrf').flush({ token: 'csrf' });
    const req = http.expectOne('/api/bookings');

    expect(req.request.body.turnstileToken).toBe(
      testCaptchaToken
    );

    req.flush(
      {
        title: 'Vừa có người đặt khung giờ này',
      },
      {
        status: 409,
        statusText: 'Conflict',
      }
    );

    await settle();

    expect(el().textContent).toContain(
      'vừa được người khác đặt'
    );

    expect(state.slot()).toBeNull();
  });
});
