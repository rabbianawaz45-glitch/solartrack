import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

/** Offline queue (specification 8.2). The field screens call add() and then flush(). */
export interface QueueRequest {
  ownerId: number;
  jobId: number | null; // null for "go off duty"
  path: string; // for example "jobs/5/start" or "duty/end"
  body: Record<string, string | number | boolean | null>;
  /** When files are present the item is sent as multipart form data. */
  files?: { field: string; blob: Blob; name: string }[];
  multipart?: boolean;
}

export interface QueueItem extends QueueRequest {
  seq?: number;
  status: 'pending' | 'rejected';
  reason?: string;
}

export const QUEUE_DB = 'solartrack-offline';
const STORE = 'items';
const CASCADE_REASON = 'An earlier step for this job was rejected';

@Injectable({ providedIn: 'root' })
export class OfflineQueue {
  private readonly http = inject(HttpClient);
  private running: Promise<void> | null = null;

  /** Items still waiting or rejected, oldest first. */
  readonly items = signal<QueueItem[]>([]);

  async add(request: QueueRequest): Promise<void> {
    // A job step is sent once. A second copy would be rejected and block the steps behind it.
    if (request.jobId !== null && (await this.all(request.ownerId)).some(
      (item) => item.status === 'pending' && item.path === request.path)) return;

    // The id is stored with the item, so every retry sends the same one. Ending duty needs none.
    const body = request.path === 'duty/end' ? request.body : {
      // The phone's time of the tap, so work synced later keeps its real time (spec 9).
      ...(/\/(start|complete|fail)$/.test(request.path) ? { clientActionAt: new Date().toISOString() } : {}),
      ...(request.path.endsWith('/report') ? { SubmittedAt: new Date().toISOString() } : {}),
      ...request.body,
      clientRequestId: crypto.randomUUID()
    };
    await this.run('readwrite', (store) => store.add({ ...request, body, status: 'pending' }));
    await this.refresh(request.ownerId);
  }

  async refresh(ownerId: number): Promise<void> {
    this.items.set(await this.all(ownerId));
  }

  async dismiss(item: QueueItem): Promise<void> {
    await this.run('readwrite', (store) => store.delete(item.seq!));
    await this.refresh(item.ownerId);
  }

  /** Sends pending items in their original order. Only one send runs at a time. */
  flush(ownerId: number): Promise<void> {
    this.running ??= this.send(ownerId).finally(() => (this.running = null));
    return this.running;
  }

  private async send(ownerId: number): Promise<void> {
    for (;;) {
      const item = (await this.all(ownerId)).find((entry) => entry.status === 'pending');
      if (!item) break;
      try {
        await firstValueFrom(this.http.post(`${environment.apiBaseUrl}/api/${item.path}`, this.payload(item)));
        await this.run('readwrite', (store) => store.delete(item.seq!));
      } catch (error) {
        // No signal, server trouble, expired sign-in or rate limit: keep everything and retry later.
        if (!this.isPermanent(error)) break;
        await this.reject(item, (error as HttpErrorResponse).error?.message ?? 'The server rejected this step.');
      }
    }
    await this.refresh(ownerId);
  }

  private isPermanent(error: unknown): boolean {
    return error instanceof HttpErrorResponse && error.status >= 400 && error.status < 500
      && error.status !== 401 && error.status !== 429;
  }

  private async reject(failed: QueueItem, reason: string): Promise<void> {
    const later = (await this.all(failed.ownerId)).filter(
      (item) => item.status === 'pending' && item.seq! > failed.seq!
        && failed.jobId !== null && item.jobId === failed.jobId
    );
    await this.run('readwrite', (store) => {
      for (const item of later) store.put({ ...item, status: 'rejected', reason: CASCADE_REASON });
      return store.put({ ...failed, status: 'rejected', reason });
    });
  }

  private payload(item: QueueItem): FormData | QueueItem['body'] {
    if (!item.multipart && !item.files?.length) return item.body;
    const form = new FormData();
    for (const [key, value] of Object.entries(item.body)) {
      if (value !== null) form.append(key, String(value));
    }
    for (const file of item.files ?? []) form.append(file.field, file.blob, file.name);
    return form;
  }

  private async all(ownerId: number): Promise<QueueItem[]> {
    const items = await this.run<QueueItem[]>('readonly', (store) => store.getAll());
    return items.filter((item) => item.ownerId === ownerId);
  }

  private async run<T>(mode: IDBTransactionMode, work: (store: IDBObjectStore) => IDBRequest): Promise<T> {
    const db = await new Promise<IDBDatabase>((resolve, reject) => {
      const open = indexedDB.open(QUEUE_DB, 2);
      open.onupgradeneeded = () => {
        if (!open.result.objectStoreNames.contains(STORE)) {
          open.result.createObjectStore(STORE, { keyPath: 'seq', autoIncrement: true });
        }
        if (!open.result.objectStoreNames.contains('snapshots')) {
          open.result.createObjectStore('snapshots', { keyPath: 'key' });
        }
      };
      open.onsuccess = () => resolve(open.result);
      open.onerror = () => reject(open.error);
    });
    try {
      return await new Promise<T>((resolve, reject) => {
        const transaction = db.transaction(STORE, mode);
        const request = work(transaction.objectStore(STORE));
        transaction.oncomplete = () => resolve(request.result as T);
        transaction.onabort = () => reject(transaction.error);
      });
    } finally {
      db.close();
    }
  }
}
