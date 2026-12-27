import { DestroyRef, ElementRef, inject, signal, type Signal, type WritableSignal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CameraService, type FacingMode } from '@yumney/shared/models';

export interface CameraStreamOptions {
  /** The element that shows the live picture. */
  video: Signal<ElementRef<HTMLVideoElement> | undefined>;
  /** Translation keys for the two ways the camera can be unavailable. */
  errorKeys: { notSupported: string; permissionDenied: string };
  /** Called when there is no camera or the user denies access to it. */
  onUnavailable?: () => void;
}

export interface CameraStream {
  /** Translation key of the current error. Components may also set their own. */
  error: WritableSignal<string | null>;
  isStreaming: Signal<boolean>;
  /** Call it once the video element exists, i.e. from `ngAfterViewInit`. */
  start(): void;
  /** Switches between the front and the back camera. */
  toggleFacing(): void;
}

/**
 * Shows the live camera picture in a video element. Must be called from an
 * injection context; the camera is switched off on teardown.
 */
export function createCameraStream({ video, errorKeys, onUnavailable }: CameraStreamOptions): CameraStream {
  const camera = inject(CameraService);
  const destroyRef = inject(DestroyRef);
  const error = signal<string | null>(null);
  const isStreaming = signal(false);
  let facingMode: FacingMode = 'environment';

  destroyRef.onDestroy(() => camera.stopCamera());

  function fail(errorKey: string): void {
    error.set(errorKey);
    onUnavailable?.();
  }

  function show(stream: MediaStream): void {
    const element = video()?.nativeElement;
    if (!element) return;

    element.srcObject = stream;
    // Autoplay may be blocked, that's fine.
    element.play?.()?.catch(() => undefined);
    isStreaming.set(true);
  }

  function open(): void {
    error.set(null);
    // Opening a camera stops the one before, so there is no picture until the new one answers.
    isStreaming.set(false);
    camera
      .openCamera(facingMode)
      .pipe(takeUntilDestroyed(destroyRef))
      .subscribe({ next: show, error: () => fail(errorKeys.permissionDenied) });
  }

  return {
    error,
    isStreaming: isStreaming.asReadonly(),
    start: () => (camera.cameraSupported() ? open() : fail(errorKeys.notSupported)),
    toggleFacing: () => {
      facingMode = facingMode === 'environment' ? 'user' : 'environment';
      open();
    },
  };
}
