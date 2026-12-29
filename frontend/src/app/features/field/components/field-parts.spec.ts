import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../../core/auth/auth.service';
import { AutoSync } from '../../../core/offline/auto-sync';
import { OfflineQueue } from '../../../core/offline/offline-queue';
import { PhotoPicker } from './photo-picker';
import { SignatureBox } from './signature-box';

describe('field parts', () => {
  it('shows an error for a file that is not a photo', async () => {
    const picker = TestBed.createComponent(PhotoPicker).componentInstance;
    await picker.addFile(new File(['x'], 'a.txt', { type: 'text/plain' }));
    expect(picker.photos().length).toBe(0);
    expect(picker.error()).toContain('could not be added');
  });

  it('reports an empty signature after Clear', () => {
    const fixture = TestBed.createComponent(SignatureBox);
    fixture.detectChanges();
    const values: (Blob | null)[] = [];
    fixture.componentInstance.signatureChange.subscribe((value) => values.push(value));
    fixture.componentInstance.clear();
    expect(values).toEqual([null]);
  });

  it('queues work under the signed-in user', async () => {
    const queue = jasmine.createSpyObj<OfflineQueue>('OfflineQueue', ['add', 'refresh', 'flush']);
    queue.add.and.resolveTo();
    queue.refresh.and.resolveTo();
    queue.flush.and.resolveTo();
    TestBed.configureTestingModule({
      providers: [
        { provide: OfflineQueue, useValue: queue },
        { provide: AuthService, useValue: { user: () => ({ id: 9 }), token: () => 't' } }
      ]
    });
    await TestBed.inject(AutoSync).submit({ jobId: 1, path: 'jobs/1/start', body: {} });
    expect(queue.add).toHaveBeenCalledOnceWith(jasmine.objectContaining({ ownerId: 9 }));
  });
});
