import { resizePhoto } from './resize-photo';

async function photo(width: number, height: number): Promise<File> {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  canvas.getContext('2d')!.fillRect(0, 0, width, height);
  const blob = await new Promise<Blob>((resolve) => canvas.toBlob((b) => resolve(b!), 'image/png'));
  return new File([blob], 'roof.png', { type: 'image/png' });
}

describe('resizePhoto', () => {
  it('shrinks a large photo and keeps its shape', async () => {
    const result = await resizePhoto(await photo(3200, 2400));
    const image = await createImageBitmap(result);
    expect([image.width, image.height]).toEqual([1600, 1200]);
    expect(result.type).toBe('image/jpeg');
    expect(result.name).toBe('roof.jpg');
    // Large images can take several seconds when the test window is in the background.
  }, 30_000);

  it('leaves a small photo unchanged', async () => {
    const original = await photo(800, 600);
    expect(await resizePhoto(original)).toBe(original);
  });

  it('rejects a file that is not an image', async () => {
    const text = new File(['hello'], 'notes.txt', { type: 'text/plain' });
    await expectAsync(resizePhoto(text)).toBeRejected();
  });
});
