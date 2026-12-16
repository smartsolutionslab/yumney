import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideYumneyIcons } from '../icons/provide-icons';
import { IconComponent } from './icon.component';

describe('IconComponent', () => {
  let fixture: ComponentFixture<IconComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [IconComponent],
      providers: [provideYumneyIcons()],
    }).compileComponents();

    fixture = TestBed.createComponent(IconComponent);
  });

  it('should render the registered icon as an svg', () => {
    fixture.componentRef.setInput('name', 'heart');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('svg')).toBeTruthy();
  });

  it('should pass the size on to the svg', () => {
    fixture.componentRef.setInput('name', 'heart');
    fixture.componentRef.setInput('size', 16);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('svg').getAttribute('width')).toBe('16');
  });
});
