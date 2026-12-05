
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';

import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';

import { provideRouter, Router } from '@angular/router';
import { Login } from './login';
import { AuthService } from '../../../core/auth.service';

@Component({
  template: '',
})
class DummyPage {}

describe('Login', () => {
  let fixture: ComponentFixture<Login>;
  let http: HttpTestingController;

  const el = () => fixture.nativeElement as HTMLElement;

  // Nhập dữ liệu vào input.
  function type(selector: string, value: string) {
    const input = el().querySelector(selector) as HTMLInputElement;

    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  // Nhấn nút Đăng nhập.
  async function submit() {
    const button = el().querySelector(
      'button[type=submit]'
    ) as HTMLButtonElement;

    button.click();

    fixture.detectChanges();

    await fixture.whenStable();

    fixture.detectChanges();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Login],

      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),

        provideRouter([
          {
            path: 'admin',
            component: DummyPage,
          },
        ]),
      ],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);

    fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
  });

  it('cho xem rồi ẩn mật khẩu mà không gửi form', () => {
    type('#password', 'mat-khau-mau');
    const password = el().querySelector<HTMLInputElement>('#password')!;
    const toggle = el().querySelector<HTMLButtonElement>('button[aria-controls="password"]')!;
    expect(password.type).toBe('password');

    toggle.click();
    fixture.detectChanges();
    expect(password.type).toBe('text');
    expect(password.value).toBe('mat-khau-mau');

    toggle.click();
    fixture.detectChanges();
    expect(password.type).toBe('password');
    http.expectNone('/api/auth/csrf');
  });

  // TEST 1
  it('chưa nhập gì thì không gọi API', async () => {
    await submit();

    http.expectNone('/api/auth/login');
    http.expectNone('/api/auth/csrf');

    expect(el().textContent).toContain(
      'Vui lòng nhập email hợp lệ'
    );
  });

  // TEST 2
  it('sai mật khẩu thì báo lỗi', async () => {
    type('#email', 'admin@studio.vn');
    type('#password', 'sai-mat-khau');

    await submit();

    // Bước 1: Lấy CSRF token trước đăng nhập.
    const csrfReq = http.expectOne('/api/auth/csrf');

    expect(csrfReq.request.method).toBe('GET');

    csrfReq.flush({
      token: 'test-csrf-token',
    });

    // Bước 2: Gửi yêu cầu đăng nhập.
    const loginReq = http.expectOne('/api/auth/login');

    expect(loginReq.request.method).toBe('POST');

    expect(loginReq.request.body).toEqual({
      email: 'admin@studio.vn',
      password: 'sai-mat-khau',
    });

    // Backend từ chối vì sai mật khẩu.
    loginReq.flush(
      null,
      {
        status: 401,
        statusText: 'Unauthorized',
      }
    );

    await fixture.whenStable();
    fixture.detectChanges();

    expect(el().textContent).toContain(
      'Sai email hoặc mật khẩu'
    );

    // Không lấy thông tin Admin khi đăng nhập thất bại.
    http.expectNone('/api/auth/me');
  });

  // TEST 3
  it('đăng nhập đúng thì lấy thông tin /me rồi vào /admin', async () => {
    type('#email', 'admin@studio.vn');
    type('#password', 'mat-khau-dung');

    await submit();

    // Bước 1: Lấy CSRF token trước đăng nhập.
    const csrfBefore = http.expectOne('/api/auth/csrf');

    expect(csrfBefore.request.method).toBe('GET');

    csrfBefore.flush({
      token: 'csrf-before-login',
    });

    // Bước 2: Đăng nhập thành công.
    const loginReq = http.expectOne('/api/auth/login');

    expect(loginReq.request.method).toBe('POST');

    expect(loginReq.request.body).toEqual({
      email: 'admin@studio.vn',
      password: 'mat-khau-dung',
    });

    loginReq.flush(null);

    // Bước 3: Lấy CSRF token mới sau khi đăng nhập.
    const csrfAfter = http.expectOne('/api/auth/csrf');

    expect(csrfAfter.request.method).toBe('GET');

    csrfAfter.flush({
      token: 'csrf-after-login',
    });

    // Bước 4: Lấy thông tin tài khoản Admin.
    const meReq = http.expectOne('/api/auth/me');

    expect(meReq.request.method).toBe('GET');

    meReq.flush({
      email: 'admin@studio.vn',
    });

    await fixture.whenStable();
    fixture.detectChanges();

    // Xác nhận AuthService lưu email.
    expect(TestBed.inject(AuthService).email()).toBe(
      'admin@studio.vn'
    );

    // Xác nhận điều hướng vào trang Admin.
    expect(TestBed.inject(Router).url).toBe('/admin');
  });
});
