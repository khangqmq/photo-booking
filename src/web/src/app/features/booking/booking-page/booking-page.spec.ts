import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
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
});
