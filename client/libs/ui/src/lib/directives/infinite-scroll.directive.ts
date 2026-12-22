import { Directive, ElementRef, OnDestroy, AfterViewInit, effect, inject, output, input } from '@angular/core';

// Starts loading before the user reaches the end of the list.
const PRELOAD_MARGIN = '600px';

/**
 * Emits `loadMore` whenever the host element comes close to the viewport, provided
 * `enabled` is true. Designed for infinite-scroll list pagination.
 *
 * Pass the loaded `items` so a page that does not fill the screen is followed by the
 * next one: the observer only reports changes, and the host stays visible then.
 *
 * Usage:
 *   <div ynInfiniteScroll [enabled]="hasMore() && !isLoading()" [items]="recipes()" (loadMore)="loadNextPage()"></div>
 */
@Directive({
  selector: '[ynInfiniteScroll]',
})
export class InfiniteScrollDirective implements AfterViewInit, OnDestroy {
  enabled = input<boolean>(true);
  items = input<readonly unknown[]>([]);
  loadMore = output<void>();

  private host = inject(ElementRef<HTMLElement>);
  private observer: IntersectionObserver | null = null;

  constructor() {
    effect(() => {
      this.items();
      // Observing again reports the current state once. Tied to the items
      // rather than `enabled`, so a failing request is not repeated in a loop.
      this.observer?.unobserve(this.host.nativeElement);
      this.observer?.observe(this.host.nativeElement);
    });
  }

  ngAfterViewInit(): void {
    this.observer = new IntersectionObserver(
      (entries) => {
        if (entries.at(-1)?.isIntersecting && this.enabled()) {
          this.loadMore.emit();
        }
      },
      { rootMargin: PRELOAD_MARGIN },
    );
    this.observer.observe(this.host.nativeElement);
  }

  ngOnDestroy(): void {
    this.observer?.disconnect();
    this.observer = null;
  }
}
