import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AdminApi } from '../../../core/admin.api';
import { AuthService } from '../../../core/auth.service';
import { problemMessage } from '../../../core/http-utils';
import { GalleryPage, GalleryPhoto } from '../../../core/models/gallery.model';

interface SelectedPhoto {
  file: File;
  preview: string;
}

@Component({
  selector: 'app-admin-gallery',
  imports: [RouterLink],
  templateUrl: './admin-gallery.html',
})
export class AdminGallery {
  private readonly api = inject(AdminApi);
  private readonly auth = inject(AuthService);
  readonly page = signal(1);
  readonly gallery = httpResource<GalleryPage>(() => `/api/gallery?page=${this.page()}`);
  readonly selected = signal<SelectedPhoto[]>([]);
  readonly busy = signal(false);
  readonly pendingDelete = signal<number | null>(null);
  readonly errors = signal<string[]>([]);
  readonly message = signal('');

  constructor() {
    inject(DestroyRef).onDestroy(() => this.clearSelection());
  }

  select(input: HTMLInputElement): void {
    this.clearSelection();
    this.message.set('');
    const selected: SelectedPhoto[] = [];
    const errors: string[] = [];
    for (const file of Array.from(input.files ?? [])) {
      if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type) || file.size === 0 || file.size > 5 * 1024 * 1024) {
        errors.push(`${file.name}: Chọn ảnh JPEG, PNG hoặc WebP tối đa 5 MB.`);
      } else {
        selected.push({ file, preview: URL.createObjectURL(file) });
      }
    }
    input.value = '';
    this.selected.set(selected);
    this.errors.set(errors);
  }

  async upload(): Promise<void> {
    const selection = this.selected();
    if (this.busy() || !selection.length) return;
    this.busy.set(true);
    this.message.set('');
    this.errors.set([]);
    const failures: string[] = [];
    let uploaded = 0;
    try {
      await firstValueFrom(this.auth.csrf());
      for (const photo of selection) {
        try {
          await firstValueFrom(this.api.uploadGalleryPhoto(photo.file));
          URL.revokeObjectURL(photo.preview);
          this.selected.update(current => current.filter(item => item !== photo));
          uploaded++;
        } catch (error) {
          failures.push(`${photo.file.name}: ${problemMessage(error as HttpErrorResponse, 'Không tải lên được ảnh.')}`);
        }
      }
      this.errors.set(failures);
      if (uploaded) {
        this.message.set(`Đã đăng ${uploaded} ảnh.`);
        if (this.page() === 1) this.gallery.reload();
        else this.page.set(1);
      }
    } catch (error) {
      this.errors.set([problemMessage(error as HttpErrorResponse)]);
    } finally {
      this.busy.set(false);
    }
  }

  async remove(photo: GalleryPhoto): Promise<void> {
    if (this.busy() || this.pendingDelete() !== photo.id) return;
    this.busy.set(true);
    this.message.set('');
    this.errors.set([]);
    try {
      await firstValueFrom(this.auth.csrf());
      await firstValueFrom(this.api.deleteGalleryPhoto(photo.id));
      this.pendingDelete.set(null);
      this.message.set('Đã xóa ảnh.');
      this.gallery.reload();
    } catch (error) {
      this.errors.set([problemMessage(error as HttpErrorResponse, 'Không xóa được ảnh.')]);
    } finally {
      this.busy.set(false);
    }
  }

  private clearSelection(): void {
    for (const photo of this.selected()) URL.revokeObjectURL(photo.preview);
    this.selected.set([]);
  }
}
