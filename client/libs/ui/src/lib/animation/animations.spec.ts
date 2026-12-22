import { springPress, staggerFadeIn } from './animations';

function animatedElement(): { element: Element; animate: ReturnType<typeof vi.fn> } {
  const element = document.createElement('div');
  const animate = vi.fn();
  element.animate = animate;
  return { element, animate };
}

describe('animations', () => {
  it('should shrink the element and bring it back when pressed', () => {
    const { element, animate } = animatedElement();

    springPress(element, 0.85);

    const [keyframes] = animate.mock.calls[0];
    expect(keyframes.map(({ scale }: { scale: number }) => scale)).toEqual([1, 0.85, 1]);
  });

  it('should start each item later than the one before when fading in a list', () => {
    const items = [animatedElement(), animatedElement(), animatedElement()];

    staggerFadeIn(items.map(({ element }) => element));

    expect(items.map(({ animate }) => animate.mock.calls[0][1].delay)).toEqual([0, 50, 100]);
  });

  it('should leave the element untouched when the browser cannot animate', () => {
    const element = document.createElement('div');

    expect(() => springPress(element)).not.toThrow();
  });
});
