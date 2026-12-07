import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../../app.routes';

describe('BookingPage', () => {
  it('giữ lời chào và hiển thị điều hướng cùng liên hệ khi chuyển sang thư viện', async () => {
    await TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    }).compileComponents();

    const harness = await RouterTestingHarness.create('/');
    const fixture = harness.fixture;
    const http = TestBed.inject(HttpTestingController);
    const page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/services').flush([]);
    http.expectOne('/api/customer/session').flush({
      name: 'Nguyễn An', email: 'an@example.com', phone: '0912345678',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const greeting = page.querySelector('header .account a[href="/profile"]')!;
    const logout = page.querySelector('header button')!;
    expect(greeting.textContent).toContain('Chào Nguyễn An');
    expect(greeting.getAttribute('href')).toBe('/profile');
    expect(logout.textContent).toContain('Đăng xuất');

    await harness.navigateByUrl('/gallery');
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/gallery?page=1').flush({ photos: [], hasMore: false });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.querySelector('main h1')?.textContent).toContain('Thư viện ảnh');
    expect(page.querySelector('header .account a[href="/profile"]')?.textContent).toContain('Chào Nguyễn An');
    expect(page.querySelector('header nav a[href="/gallery"]')?.getAttribute('aria-current')).toBe('page');
    const contacts = Array.from(page.querySelectorAll<HTMLAnchorElement>('footer a'), link => link.hostname);
    expect(contacts).toEqual(['www.instagram.com', 'www.threads.com', 'www.tiktok.com']);

    page.querySelector<HTMLButtonElement>('header button')!.click();
    http.expectOne('/api/auth/csrf').flush({ token: 'test' });
    http.expectOne('/api/customer/logout').flush(null);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.querySelector('header a[href="/account/login"]')?.textContent).toContain('Đăng nhập');
    expect(page.querySelector('main h1')?.textContent).toContain('Thư viện ảnh');

    http.expectNone('/api/customer/bookings');
    http.verify();
  });

  it('giữ cảnh báo sau khi giờ bị đặt trùng và cho chọn giờ khác', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const { fixture } = await RouterTestingHarness.create('/');
    const http = TestBed.inject(HttpTestingController);
    const page = fixture.nativeElement as HTMLElement;
    const availability = '/api/availability?date=2030-01-07&serviceId=1';
    const quote = '/api/bookings/quote?serviceId=1';
    const taken = '2030-01-07T03:00:00Z';
    const next = '2030-01-07T04:00:00Z';
    const render = () => {
      fixture.detectChanges();
      TestBed.tick();
    };
    const settle = async () => {
      await fixture.whenStable();
      render();
    };
    const input = (selector: string, value: string, event = 'input') => {
      const field = page.querySelector<HTMLInputElement>(selector)!;
      field.value = value;
      field.dispatchEvent(new Event(event));
    };

    render();
    http.expectOne('/api/services').flush([
      { id: 1, name: 'Chân dung', description: '', durationMinutes: 60, price: 500000 },
    ]);
    http.expectOne('/api/customer/session').flush({
      name: 'Nguyễn An', email: 'an@example.com', phone: '0912345678',
    });
    await settle();

    page.querySelector<HTMLButtonElement>('app-service-list button')!.click();
    render();
    input('#booking-date', '2030-01-07', 'change');
    render();
    http.expectOne(availability).flush([taken, next]);
    await settle();
    page.querySelector<HTMLButtonElement>('app-slot-picker button')!.click();
    render();
    const prices = { basePrice: 500000, makeupFee: null, overtimePer10Minutes: null, loyaltyDiscount: null };
    http.expectOne(quote).flush(prices);
    await settle();
    input('#name', 'Nguyễn An');
    input('#phone', '0912345678');
    page.querySelector<HTMLButtonElement>('app-customer-form button[type="submit"]')!.click();
    http.expectOne('/api/auth/csrf').flush({ token: 'test' });
    http.expectOne('/api/bookings').flush(
      { detail: 'Vừa có người đặt khung giờ này' }, { status: 409, statusText: 'Conflict' },
    );
    render();
    http.expectOne(availability).flush([next]);
    await settle();

    expect(page.querySelector('app-customer-form')).toBeNull();
    expect(page.querySelector('[role="alert"]')?.textContent ?? '').toContain('vừa được người khác đặt');
    expect(page.querySelector<HTMLInputElement>('#booking-date')?.value).toBe('2030-01-07');
    expect(TestBed.inject(Router).url).toBe('/');
    const remaining = page.querySelectorAll<HTMLButtonElement>('app-slot-picker button');
    expect(remaining).toHaveLength(1);
    remaining[0].click();
    render();
    http.expectOne(quote).flush(prices);
    await settle();
    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(page.querySelector('app-customer-form')).not.toBeNull();
    http.verify();
  });
});
