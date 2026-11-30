import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { BookingState } from './booking.state';
import { ServiceDto } from './models/booking.model';

const service: ServiceDto = {
  id: 1, name: 'Chân dung', description: '', durationMinutes: 60, price: 500000,
};

describe('BookingState', () => {
  let state: BookingState;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    state = TestBed.inject(BookingState);
  });

  it('ready chỉ true khi đã chọn đủ gói, ngày và giờ', () => {
    expect(state.ready()).toBe(false);
    state.chooseService(service);
    expect(state.ready()).toBe(false);
    state.chooseDate('2026-12-07');
    expect(state.ready()).toBe(false);
    state.slot.set('2026-12-07T03:00:00Z');
    expect(state.ready()).toBe(true);
  });

  it('chọn lại gói thì bỏ giờ đã chọn', () => {
    state.slot.set('2026-12-07T03:00:00Z');
    state.chooseService(service);
    expect(state.slot()).toBeNull();
  });

  it('chọn lại ngày thì bỏ giờ đã chọn', () => {
    state.slot.set('2026-12-07T03:00:00Z');
    state.chooseDate('2026-12-08');
    expect(state.slot()).toBeNull();
  });

  it('reset xóa toàn bộ lựa chọn', () => {
    state.chooseService(service);
    state.chooseDate('2026-12-07');
    state.slot.set('2026-12-07T03:00:00Z');
    state.reset();
    expect(state.service()).toBeNull();
    expect(state.date()).toBeNull();
    expect(state.slot()).toBeNull();
    expect(state.confirmed()).toBeNull();
  });
});