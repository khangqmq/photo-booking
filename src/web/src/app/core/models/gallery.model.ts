export interface GalleryPhoto {
  id: number;
  name: string;
  createdUtc: string;
}

export interface GalleryPage {
  photos: GalleryPhoto[];
  hasMore: boolean;
}
