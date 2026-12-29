import { Injectable } from '@angular/core';
import { QUEUE_DB } from './offline-queue';

const SNAPSHOTS = 'snapshots';

@Injectable({ providedIn: 'root' })
export class FieldCache {
  async put<T>(key: string, value: T): Promise<void> {
    const db = await this.open();
    try {
      await this.request(db, 'readwrite', (store) => store.put({ key, value }));
    } finally {
      db.close();
    }
  }

  async get<T>(key: string): Promise<T | null> {
    const db = await this.open();
    try {
      const record = await this.request<{ key: string; value: T } | undefined>(
        db,
        'readonly',
        (store) => store.get(key)
      );
      return record?.value ?? null;
    } finally {
      db.close();
    }
  }

  private open(): Promise<IDBDatabase> {
    return new Promise((resolve, reject) => {
      const request = indexedDB.open(QUEUE_DB, 2);
      request.onupgradeneeded = () => {
        const db = request.result;
        if (!db.objectStoreNames.contains('items')) {
          db.createObjectStore('items', { keyPath: 'seq', autoIncrement: true });
        }
        if (!db.objectStoreNames.contains(SNAPSHOTS)) {
          db.createObjectStore(SNAPSHOTS, { keyPath: 'key' });
        }
      };
      request.onsuccess = () => resolve(request.result);
      request.onerror = () => reject(request.error);
    });
  }

  private request<T>(
    db: IDBDatabase,
    mode: IDBTransactionMode,
    makeRequest: (store: IDBObjectStore) => IDBRequest<T>
  ): Promise<T> {
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(SNAPSHOTS, mode);
      const request = makeRequest(transaction.objectStore(SNAPSHOTS));
      request.onsuccess = () => resolve(request.result);
      request.onerror = () => reject(request.error);
      transaction.onabort = () => reject(transaction.error);
    });
  }
}
