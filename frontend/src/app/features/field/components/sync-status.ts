import { Component, computed, inject } from '@angular/core';
import { OfflineQueue } from '../../../core/offline/offline-queue';

@Component({
  selector: 'app-sync-status',
  template: `
    <p role="status">{{ waiting() ? 'Waiting to sync: ' + waiting() : 'Synced' }}</p>
    @for (item of rejected(); track item.seq) {
      <div role="alert">
        <span>Rejected: {{ item.path }}. {{ item.reason }}</span>
        <button type="button" (click)="queue.dismiss(item)">Dismiss</button>
      </div>
      @if (rejected().length) {
        <p>Rejected actions will not retry automatically. Fix the issue, then submit the action again.</p>
      }
    }`,
  styles: `
    p, div { font-size: 16px; }
    div { color: #b3261e; display: flex; gap: 8px; align-items: center; justify-content: space-between; }
    button { min-height: 48px; min-width: 48px; }`
})
export class SyncStatus {
  readonly queue = inject(OfflineQueue);
  readonly waiting = computed(() => this.queue.items().filter((item) => item.status === 'pending').length);
  readonly rejected = computed(() => this.queue.items().filter((item) => item.status === 'rejected'));
}
