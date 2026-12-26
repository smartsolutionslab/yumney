import { Component, ChangeDetectionStrategy, ElementRef, inject, output, signal, viewChild, AfterViewInit, OnDestroy } from '@angular/core';
import { TranslocoModule } from '@jsverse/transloco';
import { LucideAngularModule } from 'lucide-angular';
import { CameraService } from '@yumney/shared/models';
import { springPress, prefersReducedMotion } from '../animation/animations';
import { createCameraStream } from '../camera/camera-stream';

interface CapturedPhoto {
  id: string;
  blob: Blob;
  url: string;
}

@Component({
  selector: 'yn-camera-capture',
  imports: [TranslocoModule, LucideAngularModule],
  templateUrl: './camera-capture.component.html',
  styleUrl: './camera-capture.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CameraCaptureComponent implements AfterViewInit, OnDestroy {
  capturedReady = output<File[]>();
  cancelled = output<void>();
  fallbackRequested = output<void>();

  videoRef = viewChild<ElementRef<HTMLVideoElement>>('video');
  captureBtn = viewChild<ElementRef<HTMLButtonElement>>('captureBtn');

  protected camera = inject(CameraService);

  private stream = createCameraStream({
    video: this.videoRef,
    errorKeys: { notSupported: 'camera.errors.notSupported', permissionDenied: 'camera.errors.permissionDenied' },
    onUnavailable: () => this.fallbackRequested.emit(),
  });
  protected error = this.stream.error;
  protected isStreaming = this.stream.isStreaming;
  protected captures = signal<CapturedPhoto[]>([]);

  ngAfterViewInit(): void {
    this.stream.start();
  }

  ngOnDestroy(): void {
    this.releaseAllPhotos();
  }

  protected onCapture(): void {
    const video = this.videoRef()?.nativeElement;
    if (!video) return;

    const btn = this.captureBtn()?.nativeElement;
    if (btn && !prefersReducedMotion()) {
      springPress(btn);
    }

    this.camera
      .captureFrame(video)
      .then((blob) => {
        const url = URL.createObjectURL(blob);
        const id = `${Date.now()}-${Math.random().toString(36).substring(2, 9)}`;
        this.captures.update((list) => [...list, { id, blob, url }]);
      })
      .catch(() => this.error.set('camera.errors.captureFailed'));
  }

  protected onToggleFacing(): void {
    this.stream.toggleFacing();
  }

  protected onDeleteCapture(id: string): void {
    this.captures.update((list) => {
      const photo = list.find((entry) => entry.id === id);
      if (photo) URL.revokeObjectURL(photo.url);
      return list.filter((entry) => entry.id !== id);
    });
  }

  protected onDone(): void {
    const photos = this.captures();
    if (photos.length === 0) return;

    const files = photos.map((photo, index) => this.camera.blobToFile(photo.blob, `scan-${index + 1}.jpg`));
    this.capturedReady.emit(files);
  }

  protected onCancel(): void {
    this.cancelled.emit();
  }

  protected onUseGallery(): void {
    this.fallbackRequested.emit();
  }

  private releaseAllPhotos(): void {
    this.captures().forEach((photo) => URL.revokeObjectURL(photo.url));
  }
}
