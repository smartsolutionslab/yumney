import {
  Component,
  ChangeDetectionStrategy,
  ElementRef,
  inject,
  output,
  signal,
  viewChild,
  AfterViewInit,
  DestroyRef,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslocoModule } from '@jsverse/transloco';
import { LucideAngularModule } from 'lucide-angular';
import { CameraService, IngredientRecognitionService } from '@yumney/shared/models';
import type { RecognizedIngredient } from '@yumney/shared/api-recipes';
import { createCameraStream } from '../camera/camera-stream';

@Component({
  selector: 'yn-ingredient-scanner',
  imports: [TranslocoModule, LucideAngularModule],
  templateUrl: './ingredient-scanner.component.html',
  styleUrl: './ingredient-scanner.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IngredientScannerComponent implements AfterViewInit {
  ingredientsConfirmed = output<RecognizedIngredient[]>();
  cancelled = output<void>();

  videoRef = viewChild<ElementRef<HTMLVideoElement>>('video');

  protected camera = inject(CameraService);
  protected recognition = inject(IngredientRecognitionService);
  private destroyRef = inject(DestroyRef);

  private stream = createCameraStream({
    video: this.videoRef,
    errorKeys: { notSupported: 'scanner.errors.notSupported', permissionDenied: 'scanner.errors.permissionDenied' },
  });
  protected error = this.stream.error;
  protected isStreaming = this.stream.isStreaming;
  protected isScanning = signal(false);
  protected ingredients = signal<RecognizedIngredient[]>([]);
  protected lastScanAt = signal<number>(0);

  ngAfterViewInit(): void {
    this.stream.start();
  }

  protected onScan(): void {
    const video = this.videoRef()?.nativeElement;
    if (!video || this.isScanning()) return;

    this.isScanning.set(true);
    this.error.set(null);

    this.camera
      .captureFrame(video)
      .then((blob) => {
        this.recognition
          .recognize(blob)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: (response) => {
              const merged = this.recognition.mergeIngredients(this.ingredients(), response.ingredients);
              this.ingredients.set(merged);
              this.lastScanAt.set(Date.now());
              this.isScanning.set(false);

              if (response.ingredients.length === 0) {
                this.error.set('scanner.errors.nothingDetected');
              }
            },
            error: () => {
              this.error.set('scanner.errors.recognitionFailed');
              this.isScanning.set(false);
            },
          });
      })
      .catch(() => {
        this.error.set('scanner.errors.captureFailed');
        this.isScanning.set(false);
      });
  }

  protected onRemoveIngredient(name: string): void {
    this.ingredients.update((list) => list.filter((ingredient) => ingredient.name !== name));
  }

  protected onToggleFacing(): void {
    this.stream.toggleFacing();
  }

  protected onConfirm(): void {
    if (this.ingredients().length === 0) return;
    this.ingredientsConfirmed.emit(this.ingredients());
  }

  protected onCancel(): void {
    this.cancelled.emit();
  }

  protected confidenceLevel(confidence: number): 'high' | 'medium' | 'low' {
    return this.recognition.confidenceLevel(confidence);
  }
}
