import { shrinkPhoto } from './shrink-photo';

describe('shrinkPhoto', () => {
  const photo = new File([new Uint8Array(5000)], 'IMG_1.png', { type: 'image/png' });
  let drawImage: ReturnType<typeof vi.fn>;

  function givenPhotoOf(width: number, height: number, encodedBytes = 1000): void {
    vi.stubGlobal('createImageBitmap', vi.fn().mockResolvedValue({ width, height, close: vi.fn() }));
    drawImage = vi.fn();
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage } as unknown as null);
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation((callback) =>
      callback(new Blob([new Uint8Array(encodedBytes)], { type: 'image/jpeg' })),
    );
  }

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('should scale the longer edge down to 2000 px and keep the proportions', async () => {
    givenPhotoOf(3000, 4000);

    const result = await shrinkPhoto(photo);

    expect(drawImage).toHaveBeenCalledWith(expect.anything(), 0, 0, 1500, 2000);
    expect(result).toMatchObject({ name: 'IMG_1.jpg', type: 'image/jpeg', size: 1000 });
  });

  it('should keep a photo that is small enough', async () => {
    givenPhotoOf(1600, 1200);

    expect(await shrinkPhoto(photo)).toBe(photo);
  });

  it('should keep the original when the result would be larger', async () => {
    givenPhotoOf(3000, 4000, 9000);

    expect(await shrinkPhoto(photo)).toBe(photo);
  });

  it('should keep the original when the browser cannot decode it', async () => {
    vi.stubGlobal('createImageBitmap', vi.fn().mockRejectedValue(new Error('unsupported')));

    expect(await shrinkPhoto(photo)).toBe(photo);
  });
});
