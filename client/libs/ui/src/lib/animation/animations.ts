// Decelerating curve, equals a quadratic ease-out.
const EASE_OUT = 'cubic-bezier(0.33, 1, 0.68, 1)';

const PRESS_DURATION_MS = 200;
const FADE_DURATION_MS = 400;
const FADE_STAGGER_MS = 50;
const FADE_OFFSET_PX = 16;

/**
 * Press effect for buttons and cards: shrinks the element briefly.
 */
export function springPress(element: Element, scale = 0.96): void {
  animate(element, [{ scale: 1, easing: EASE_OUT }, { scale }, { scale: 1 }], { duration: PRESS_DURATION_MS });
}

/**
 * Staggered fade in — for lists of items
 */
export function staggerFadeIn(elements: Iterable<Element>): void {
  [...elements].forEach((element, index) => {
    animate(
      element,
      [
        { opacity: 0, translate: `0 ${FADE_OFFSET_PX}px` },
        { opacity: 1, translate: '0 0' },
      ],
      // Backwards fill keeps an item hidden until its turn; afterwards its own styles apply again.
      { duration: FADE_DURATION_MS, delay: index * FADE_STAGGER_MS, easing: EASE_OUT, fill: 'backwards' },
    );
  });
}

/**
 * Check if user prefers reduced motion
 */
export function prefersReducedMotion(): boolean {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') {
    return false;
  }
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

// Animations are decoration: where the Web Animations API is missing (jsdom), the element just appears.
function animate(element: Element, keyframes: Keyframe[], options: KeyframeAnimationOptions): void {
  if (typeof element.animate === 'function') element.animate(keyframes, options);
}
