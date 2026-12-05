import { Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { BookingState } from '../../../core/booking.state';
import { todayInVietnam } from '../../../core/date-utils';

@Component({
  selector: 'app-slot-picker',
  imports: [DatePipe],
  templateUrl: './slot-picker.html',
})
export class SlotPicker {
  state = inject(BookingState);

  // Không cho chọn ngày đã qua
  today = todayInVietnam();

  onDate(e: Event) {
    const value = (e.target as HTMLInputElement).value;
    if (value) {
      this.state.chooseDate(value);
    }
  }

  // Giữ nguyên chuỗi class đầy đủ ở đây để Tailwind quét được
  slotClass(s: string) {
    return this.state.slot() === s
      ? 'border-brand-600 bg-brand-600 text-white'
      : 'border-gray-300 bg-white text-gray-700 hover:border-brand-500 hover:bg-brand-50';
  }
}