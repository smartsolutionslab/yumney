import { Injectable, inject } from '@angular/core';
import { createAsyncState, ERROR_MAPS, ToastService } from '@yumney/shared/models';
import { ShoppingApiService } from '../api';

/** Hands the list to another app, or to the clipboard where the browser cannot share. */
@Injectable()
export class MergedListExportService {
  private api = inject(ShoppingApiService);
  private toasts = inject(ToastService);
  private exportState = createAsyncState();

  export(onError: (errorKey: string) => void): void {
    this.exportState.execute(
      this.api.exportList(),
      ERROR_MAPS.shopping.merged.export,
      (text) => {
        if (text.trim().length === 0) {
          this.toasts.info('shopping.export.nothing');
          return;
        }

        if (navigator.share) {
          navigator
            .share({ text })
            .then(() => this.toasts.success('shopping.export.shared'))
            .catch((shareError: unknown) => {
              // AbortError = user dismissed share sheet; do not fall back.
              if (shareError instanceof DOMException && shareError.name === 'AbortError') return;
              this.copyToClipboard(text, onError);
            });
        } else {
          this.copyToClipboard(text, onError);
        }
      },
      onError,
    );
  }

  private copyToClipboard(text: string, onError: (errorKey: string) => void): void {
    navigator.clipboard
      .writeText(text)
      .then(() => this.toasts.success('shopping.export.copied'))
      .catch(() => onError('shopping.errors.exportFailed'));
  }
}
