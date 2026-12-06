import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { AdminApi } from '../../../core/admin.api';
import { AdminServiceDto } from '../../../core/models/admin.model';
import { problemMessage } from '../../../core/http-utils';
import { BookingFeesPanel } from './booking-fees-panel';
import { NgClass } from '@angular/common';

@Component({
  selector: 'app-admin-services',
  imports: [ReactiveFormsModule, CurrencyPipe, BookingFeesPanel],
  templateUrl: './admin-services.html',
})
export class AdminServices implements OnInit {
  private api = inject(AdminApi);

  items = signal<AdminServiceDto[]>([]);
  loading = signal(true);
  formOpen = signal(false);
  editingId = signal<number | null>(null);
  saving = signal(false);
  message = signal<string | null>(null);
  error = signal<string | null>(null);

  // Thời lượng phải là bội số của 30 phút (mỗi ô giờ là 30 phút)
  durations = [30, 60, 90, 120, 150, 180, 240];

  form = new FormGroup({
    name: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(100)],
    }),
    description: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(500)],
    }),
    durationMinutes: new FormControl(60, { nonNullable: true, validators: [Validators.required] }),
    price: new FormControl(0, {
      nonNullable: true,
      validators: [Validators.required, Validators.min(0)],
    }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.api.services().subscribe({
      next: (list) => {
        this.items.set(list);
        this.loading.set(false);
      },
      error: (e: HttpErrorResponse) => {
        this.loading.set(false);
        this.error.set(problemMessage(e, 'Không tải được danh sách gói.'));
      },
    });
  }

  invalid(name: string): boolean {
    const c = this.form.get(name);
    return !!c && c.invalid && (c.touched || c.dirty);
  }

  startNew() {
    this.editingId.set(null);
    this.form.reset({ name: '', description: '', durationMinutes: 60, price: 0, isActive: true });
    this.error.set(null);
    this.formOpen.set(true);
  }

  startEdit(s: AdminServiceDto) {
    this.editingId.set(s.id);
    this.form.reset({
      name: s.name,
      description: s.description,
      durationMinutes: s.durationMinutes,
      price: s.price,
      isActive: s.isActive,
    });
    this.error.set(null);
    this.formOpen.set(true);
  }

  closeForm() {
    this.formOpen.set(false);
  }

  save() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const req = this.form.getRawValue();
    const id = this.editingId();
    const call = id === null ? this.api.createService(req) : this.api.updateService(id, req);

    this.saving.set(true);
    this.error.set(null);
    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.formOpen.set(false);
        this.message.set('Đã lưu gói chụp.');
        this.load();
      },
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(problemMessage(e));
      },
    });
  }

  // Bật/tắt thay vì xóa, để không mất lịch sử đơn
  toggleActive(s: AdminServiceDto) {
    this.message.set(null);
    this.api
      .updateService(s.id, {
        name: s.name,
        description: s.description,
        durationMinutes: s.durationMinutes,
        price: s.price,
        isActive: !s.isActive,
      })
      .subscribe({
        next: () => this.load(),
        error: (e: HttpErrorResponse) => this.error.set(problemMessage(e)),
      });
  }
}
