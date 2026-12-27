/**
 * Shrinks a phone photo before upload. The longest side becomes at most `maxSide` pixels.
 * Small JPEG and PNG files are returned unchanged; everything else is saved as JPEG.
 */
export async function resizePhoto(file: File, maxSide = 1600, quality = 0.8): Promise<File> {
  const image = await createImageBitmap(file, { imageOrientation: 'from-image' });
  try {
    const scale = Math.min(1, maxSide / Math.max(image.width, image.height));
    const accepted = file.type === 'image/jpeg' || file.type === 'image/png';
    if (scale === 1 && accepted) return file;

    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(image.width * scale));
    canvas.height = Math.max(1, Math.round(image.height * scale));
    const context = canvas.getContext('2d');
    if (!context) throw new Error('This browser cannot resize photos.');
    // JPEG has no transparency, so transparent areas are painted white.
    context.fillStyle = '#ffffff';
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.drawImage(image, 0, 0, canvas.width, canvas.height);

    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality));
    if (!blob) throw new Error('The photo could not be resized.');
    return new File([blob], file.name.replace(/\.[^.]*$/, '') + '.jpg', { type: 'image/jpeg' });
  } finally {
    image.close();
  }
}
