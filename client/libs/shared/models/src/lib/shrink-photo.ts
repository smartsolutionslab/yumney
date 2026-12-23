// Enough to read a printed recipe, and far below the 10 MB per photo the API accepts.
const MAX_EDGE_PX = 2000;
const JPEG_QUALITY = 0.85;

/**
 * Scales a large photo down before upload. A phone photo of 5 to 12 MB becomes a
 * few hundred KB. Returns the original when it is small already or the browser
 * cannot decode it; the API then decides.
 */
export async function shrinkPhoto(photo: File): Promise<File> {
  try {
    const bitmap = await createImageBitmap(photo);
    const scale = MAX_EDGE_PX / Math.max(bitmap.width, bitmap.height);
    if (scale >= 1) {
      bitmap.close();
      return photo;
    }

    const canvas = document.createElement('canvas');
    canvas.width = Math.round(bitmap.width * scale);
    canvas.height = Math.round(bitmap.height * scale);
    canvas.getContext('2d')?.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    bitmap.close();

    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', JPEG_QUALITY));
    if (!blob || blob.size >= photo.size) return photo;
    return new File([blob], photo.name.replace(/\.\w+$/, '.jpg'), { type: blob.type, lastModified: photo.lastModified });
  } catch {
    return photo;
  }
}
