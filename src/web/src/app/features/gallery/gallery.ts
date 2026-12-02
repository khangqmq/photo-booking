import { httpResource } from '@angular/common/http';
import { Component, signal } from '@angular/core';
import { GalleryPage, GalleryPhoto } from '../../core/models/gallery.model';

@Component({
  selector: 'app-gallery',
  templateUrl: './gallery.html',
})
export class Gallery {
  readonly page = signal(1);
  readonly gallery = httpResource<GalleryPage>(() => `/api/gallery?page=${this.page()}`);
  readonly selected = signal<GalleryPhoto | null>(null);

  open(photo: GalleryPhoto, viewer: HTMLDialogElement): void {
    this.selected.set(photo);
    viewer.showModal();
  }
}
