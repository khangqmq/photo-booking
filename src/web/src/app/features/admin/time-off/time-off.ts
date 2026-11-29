import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AdminApi } from '../../../core/admin.api';
import { AdminBookingDto, TimeOffDto } from '../../../core/models/admin.model';
import { problemMessage } from '../../../core/http-utils';
import { dayLabelVi, todayInVietnam } from '../../../core/date-utils';

@Component({
  selector: 'app-time-off',
  imports: [ReactiveFormsModule, DatePipe, RouterLink],
  templateUrl: './time-off.html',
})
export class TimeOff implements OnInit {
  private api = inject(AdminApi);

  items = signal<TimeOffDto[]>([]);
  conflicts = signal<AdminBookingDto[]>([]);
  loading = signal(true);
  saving = signal(false);
  message = signal<string | null>(null);
  error = signal<string | null>(null);

  today = todayInVietnam();
  dayLabel = dayLabelVi;

  form = new FormGroup({
    fromDate: new FormControl(todayInVietnam(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    toDate: new FormControl(todayInVietnam(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(200)] }),
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.api.timeOffs().subscribe({
      next: (list) => {
        this.items.set(list);
        this.loading.set(false);
      },
      error: (e: HttpErrorResponse) => {
        this.loading.set(false);
        this.error.set(problemMessage(e, 'Không tải được danh sách ngày nghỉ.'));
      },
    });
  }

  add() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    if (v.toDate < v.fromDate) {
      this.error.set('Ngày kết thúc phải từ ngày bắt đầu trở đi.');
      return;
    }

    this.saving.set(true);
    this.error.set(null);
    this.message.set(null);
    this.conflicts.set([]);

    this.api.addTimeOff(v).subscribe({
      next: (r) => {
        this.saving.set(false);
        this.message.set('Đã thêm ngày nghỉ. Khách sẽ không còn thấy các giờ trong khoảng này.');
        this.conflicts.set(r.conflicts);
        this.form.patchValue({ reason: '' });
        this.load();
      },
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(problemMessage(e));
      },
    });
  }

  remove(t: TimeOffDto) {
    if (!confirm('Xóa ngày nghỉ này? Các giờ trong khoảng đó sẽ mở lại cho khách đặt.')) return;
    this.api.deleteTimeOff(t.id).subscribe({
      next: () => {
        this.message.set('Đã xóa ngày nghỉ.');
        this.conflicts.set([]);
        this.load();
      },
      error: (e: HttpErrorResponse) => this.error.set(problemMessage(e)),
    });
  }
}