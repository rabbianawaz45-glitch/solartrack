import { Component, OnDestroy, output, signal } from '@angular/core';
import { resizePhoto } from '../../../shared/utils/resize-photo';

const MAX_BYTES = 10 * 1024 * 1024;

@Component({
  selector: 'app-photo-picker',
  template: `
    <label class="add">+ Add photo
      <input type="file" accept="image/jpeg,image/png" capture="environment" hidden (change)="pick($event)" />
    </label>
    @if (busy()) { <p role="status">Preparing photo…</p> }
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    <ul>
      @for (photo of photos(); track photo.url) {
        <li><img [src]="photo.url" alt="Job photo" /><button type="button" (click)="remove(photo.url)">Remove</button></li>
      } @empty { <li>No photos yet.</li> }
    </ul>`,
  styles: `
    .add, button { display: inline-flex; align-items: center; justify-content: center; min-height: 48px;
      padding: 0 16px; font-size: 16px; border: 1px solid #005cbb; border-radius: 24px; background: #fff; color: #005cbb; }
    ul { display: flex; flex-wrap: wrap; gap: 12px; padding: 0; list-style: none; }
    li { display: grid; gap: 4px; }
    img { width: 120px; height: 120px; object-fit: cover; border-radius: 8px; }
    .error { color: #b3261e; }`
})
export class PhotoPicker implements OnDestroy {
  readonly photosChange = output<File[]>();
  readonly photos = signal<{ file: File; url: string }[]>([]);
  readonly busy = signal(false);
  readonly error = signal('');

  async pick(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) await this.addFile(file);
  }

  async addFile(file: File): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try {
      const small = await resizePhoto(file);
      if (small.size > MAX_BYTES) throw new Error('too large');
      this.photos.update((list) => [...list, { file: small, url: URL.createObjectURL(small) }]);
      this.emit();
    } catch {
      this.error.set('That photo could not be added. Use a JPEG or PNG under 10 MB.');
    } finally {
      this.busy.set(false);
    }
  }

  remove(url: string): void {
    if (!confirm('Remove this photo?')) return;
    URL.revokeObjectURL(url);
    this.photos.update((list) => list.filter((photo) => photo.url !== url));
    this.emit();
  }

  ngOnDestroy(): void {
    this.photos().forEach((photo) => URL.revokeObjectURL(photo.url));
  }

  private emit(): void {
    this.photosChange.emit(this.photos().map((photo) => photo.file));
  }
}
