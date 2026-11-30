import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { SlotPicker } from './slot-picker';
import { BookingState } from '../../../core/booking.state';

const URL = '/api/availability?date=2026-12-07&serviceId=1';

describe('SlotPicker', () => {
  let fixture: ComponentFixture<SlotPicker>;
  let http: HttpTestingController;
  let state: BookingState;

  const el = () => fixture.nativeElement as HTMLElement;
  const slotLabels = () =>
    Array.from(el().querySelectorAll('ul button')).map((b) => b.textContent?.trim());

  async function settle() {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function chooseServiceAndDate() {
    state.service.set({ id: 1, name: 'Chân dung', description: '', durationMinutes: 60, price: 500000 });
    state.date.set('2026-12-07');
    fixture.detectChanges();
    TestBed.tick();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SlotPicker],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    state = TestBed.inject(BookingState);
    fixture = TestBed.createComponent(SlotPicker);
    fixture.detectChanges();
  });

  it('nhắc chọn gói trước và khóa ô chọn ngày', () => {
    expect(el().textContent).toContain('Vui lòng chọn gói chụp trước');
    expect((el().querySelector('#booking-date') as HTMLInputElement).disabled).toBe(true);
  });

  it('hiển thị các giờ trống theo giờ Việt Nam', async () => {
    await chooseServiceAndDate();
    http.expectOne(URL).flush(['2026-12-07T02:00:00Z', '2026-12-07T02:30:00Z']);
    await settle();

    expect(slotLabels()).toEqual(['09:00', '09:30']);
  });

  it('báo hết chỗ khi API trả danh sách rỗng', async () => {
    await chooseServiceAndDate();
    http.expectOne(URL).flush([]);
    await settle();

    expect(el().textContent).toContain('Ngày này đã hết chỗ');
  });

  it('báo lỗi khi API lỗi', async () => {
    await chooseServiceAndDate();
    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(el().textContent).toContain('Không thể tải danh sách khung giờ');
  });

  it('bấm một giờ thì lưu vào state', async () => {
    await chooseServiceAndDate();
    http.expectOne(URL).flush(['2026-12-07T02:00:00Z', '2026-12-07T02:30:00Z']);
    await settle();

    (el().querySelectorAll('ul button')[1] as HTMLButtonElement).click();
    await settle();

    expect(state.slot()).toBe('2026-12-07T02:30:00Z');
  });
});