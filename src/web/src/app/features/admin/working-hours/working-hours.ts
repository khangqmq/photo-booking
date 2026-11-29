import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { AdminApi } from '../../../core/admin.api';
import { WorkingHourDto } from '../../../core/models/admin.model';
import { problemMessage } from '../../../core/http-utils';

interface Row {
  day: number;
  label: string;
  open: boolean;
  start: string;
  end: string;
}

const ORDER = [1, 2, 3, 4, 5, 6, 0]; // Thứ Hai đến Chủ Nhật
const LABELS: Record<number, string> = {
  1: 'Thứ Hai', 2: 'Thứ Ba', 3: 'Thứ Tư', 4: 'Thứ Năm',
  5: 'Thứ Sáu', 6: 'Thứ Bảy', 0: 'Chủ Nhật',
};

@Component({
  selector: 'app-working-hours',
  templateUrl: './working-hours.html',
})
export class WorkingHours implements OnInit {
  private api = inject(AdminApi);

  rows = signal<Row[]>(
    ORDER.map((d) => ({ day: d, label: LABELS[d], open: false, start: '09:00', end: '17:00' })),
  );
  loading = signal(true);
  saving = signal(false);
  message = signal<string | null>(null);
  error = signal<string | null>(null);

  ngOnInit() {
    this.api.workingHours().subscribe({
      next: (list) => {
        this.rows.update((rows) =>
          rows.map((r) => {
            const w = list.find((x) => x.day === r.day);
            return w ? { ...r, open: true, start: w.start, end: w.end } : r;
          }),
        );
        this.loading.set(false);
      },
      error: (e: HttpErrorResponse) => {
        this.loading.set(false);
        this.error.set(problemMessage(e, 'Không tải được giờ làm việc.'));
      },
    });
  }

  toggle(i: number, e: Event) {
    this.patch(i, { open: (e.target as HTMLInputElement).checked });
  }

  setTime(i: number, field: 'start' | 'end', e: Event) {
    const v = (e.target as HTMLInputElement).value;
    if (field === 'start') this.patch(i, { start: v });
    else this.patch(i, { end: v });
  }

  private patch(i: number, p: Partial<Row>) {
    this.rows.update((rows) => rows.map((r, idx) => (idx === i ? { ...r, ...p } : r)));
  }

  save() {
    this.message.set(null);
    this.error.set(null);

    const open = this.rows().filter((r) => r.open);
    const bad = open.find((r) => !r.start || !r.end || r.start >= r.end);
    if (bad) {
      this.error.set(bad.label + ': giờ mở phải sớm hơn giờ đóng.');
      return;
    }

    const body: WorkingHourDto[] = open.map((r) => ({ day: r.day, start: r.start, end: r.end }));
    this.saving.set(true);
    this.api.saveWorkingHours(body).subscribe({
      next: () => {
        this.saving.set(false);
        this.message.set('Đã lưu giờ làm việc. Các đơn đã đặt không bị ảnh hưởng.');
      },
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(problemMessage(e));
      },
    });
  }
}