import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { InfiniteScrollDirective } from './infinite-scroll.directive';

// Reports the current visibility whenever an element is observed, like a real browser.
let isVisible: boolean;

class FakeIntersectionObserver {
  constructor(private callback: (entries: { isIntersecting: boolean }[]) => void) {}
  observe(): void {
    this.callback([{ isIntersecting: isVisible }]);
  }
  unobserve(): void {
    /* nothing to stop */
  }
  disconnect(): void {
    /* nothing to stop */
  }
}

@Component({
  imports: [InfiniteScrollDirective],
  template: `<div ynInfiniteScroll [enabled]="enabled()" [items]="items()" (loadMore)="onLoadMore()"></div>`,
})
class HostComponent {
  enabled = signal(true);
  items = signal([1]);
  onLoadMore = vi.fn();
}

describe('InfiniteScrollDirective', () => {
  let fixture: ComponentFixture<HostComponent>;
  let onLoadMore: ReturnType<typeof vi.fn>;

  function render(): void {
    fixture = TestBed.createComponent(HostComponent);
    onLoadMore = fixture.componentInstance.onLoadMore;
    fixture.detectChanges();
  }

  beforeEach(() => {
    isVisible = true;
    vi.stubGlobal('IntersectionObserver', FakeIntersectionObserver);
  });

  afterEach(() => vi.unstubAllGlobals());

  it('should load the next page when the end of the list is visible', () => {
    render();

    expect(onLoadMore).toHaveBeenCalledTimes(1);
  });

  it('should keep loading when a page does not fill the screen', () => {
    render();

    fixture.componentInstance.items.set([1, 2]);
    fixture.detectChanges();

    expect(onLoadMore).toHaveBeenCalledTimes(2);
  });

  it('should not repeat a request when it failed and no items arrived', () => {
    render();

    fixture.componentInstance.enabled.set(false);
    fixture.detectChanges();
    fixture.componentInstance.enabled.set(true);
    fixture.detectChanges();

    expect(onLoadMore).toHaveBeenCalledTimes(1);
  });

  it('should not load when the end of the list is out of sight', () => {
    isVisible = false;
    render();

    expect(onLoadMore).not.toHaveBeenCalled();
  });
});
