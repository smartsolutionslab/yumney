import { Component, Type, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { of, throwError } from 'rxjs';
import { ImportRecipeResponse, RecipeApiService, RecognizedIngredient } from '@yumney/shared/api-recipes';
import { CameraService, setupTranslocoTesting } from '@yumney/shared/models';
import { IngredientsToastComponent, provideYumneyIcons } from '@yumney/ui';
import { CameraCaptureComponent, IngredientScannerComponent } from '@yumney/ui/capture';
import { ImportPanelComponent } from './import-panel.component';

@Component({ selector: 'yn-camera-capture', template: '' })
class CameraCaptureStubComponent {
  capturedReady = output<File[]>();
  cancelled = output<void>();
  fallbackRequested = output<void>();
}

@Component({ selector: 'yn-ingredient-scanner', template: '' })
class IngredientScannerStubComponent {
  ingredientsConfirmed = output<RecognizedIngredient[]>();
  cancelled = output<void>();
}

const recipe: ImportRecipeResponse = {
  title: 'Pasta Carbonara',
  description: null,
  ingredients: [{ name: 'Spaghetti', amount: 400, unit: 'g' }],
  steps: [{ number: 1, description: 'Cook pasta' }],
  servings: 4,
  prepTimeMinutes: null,
  cookTimeMinutes: null,
  difficulty: null,
  imageUrl: null,
};

const en = {
  dashboard: { photoImport: { scanRecipe: 'Scan recipe', scanIngredients: 'Scan ingredients' } },
};

describe('ImportPanelComponent', () => {
  let fixture: ComponentFixture<ImportPanelComponent>;
  let component: ImportPanelComponent;
  let importFromPhotos: ReturnType<typeof vi.fn>;
  const cameraSupported = signal(true);

  beforeEach(() => {
    cameraSupported.set(true);
    importFromPhotos = vi.fn().mockReturnValue(of(recipe));

    TestBed.configureTestingModule({
      imports: [ImportPanelComponent, setupTranslocoTesting(en)],
      providers: [
        provideYumneyIcons(),
        { provide: RecipeApiService, useValue: { importFromPhotos } },
        { provide: CameraService, useValue: { cameraSupported } },
      ],
    }).overrideComponent(ImportPanelComponent, {
      remove: { imports: [CameraCaptureComponent, IngredientScannerComponent] },
      add: { imports: [CameraCaptureStubComponent, IngredientScannerStubComponent] },
    });

    fixture = TestBed.createComponent(ImportPanelComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  const toggle = (): HTMLButtonElement => fixture.nativeElement.querySelector('[data-testid="import-toggle"]');
  const isExpanded = (): boolean => fixture.nativeElement.querySelector('.import-content') !== null;
  const buttonLabelled = (label: string): HTMLButtonElement | undefined =>
    Array.from<HTMLButtonElement>(fixture.nativeElement.querySelectorAll('button')).find((button) => button.textContent?.includes(label));

  async function settle(): Promise<void> {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const find = <T>(type: Type<T>): T | undefined => fixture.debugElement.query(By.directive(type))?.componentInstance;

  // Camera and scanner sit in @defer blocks, which load on idle.
  async function open<T>(label: string, type: Type<T>): Promise<T> {
    buttonLabelled(label)?.click();
    return vi.waitFor(() => {
      fixture.detectChanges();
      const opened = find(type);
      if (!opened) throw new Error(`${label} did not open`);
      return opened;
    });
  }

  async function selectPhotos(photos: File[]): Promise<void> {
    const input: HTMLInputElement = fixture.nativeElement.querySelector('[data-testid="photo-upload-input"]');
    Object.defineProperty(input, 'files', { value: photos });
    input.dispatchEvent(new Event('change'));
    await settle();
  }

  it('should open and close the section when the toggle is clicked', () => {
    expect(isExpanded()).toBe(false);

    toggle().click();
    fixture.detectChanges();
    expect(isExpanded()).toBe(true);

    toggle().click();
    fixture.detectChanges();
    expect(isExpanded()).toBe(false);
  });

  it('should leave the section closed when there is no shared URL', () => {
    fixture.componentRef.setInput('sharedUrl', null);
    fixture.detectChanges();

    expect(isExpanded()).toBe(false);
  });

  it('should not offer the camera when the device has none', () => {
    cameraSupported.set(false);
    component.expand();
    fixture.detectChanges();

    expect(buttonLabelled('Scan recipe')).toBeUndefined();
    expect(buttonLabelled('Scan ingredients')).toBeUndefined();
  });

  describe('with an open section', () => {
    const photo = new File(['photo'], 'recipe.jpg', { type: 'image/jpeg' });

    beforeEach(() => {
      component.expand();
      fixture.detectChanges();
    });

    it('should import the selected photos', async () => {
      component.sourceUrl.set('https://example.com/previous');

      await selectPhotos([photo]);

      expect(importFromPhotos).toHaveBeenCalledWith([photo]);
      expect(component.extractedRecipe()).toEqual(recipe);
      expect(component.sourceUrl()).toBeNull();
    });

    it('should not import when no photo was selected', async () => {
      component.serverError.set('previous error');

      await selectPhotos([]);

      expect(importFromPhotos).not.toHaveBeenCalled();
      expect(component.serverError()).toBe('previous error');
    });

    it('should show an error when the photos cannot be imported', async () => {
      importFromPhotos.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));

      await selectPhotos([photo]);

      expect(component.serverError()).toBeTruthy();
      expect(component.extractedRecipe()).toBeNull();
    });

    it('should import the photos taken with the camera and close it', async () => {
      const camera = await open('Scan recipe', CameraCaptureStubComponent);

      camera.capturedReady.emit([photo]);
      await settle();

      expect(importFromPhotos).toHaveBeenCalledWith([photo]);
      expect(find(CameraCaptureStubComponent)).toBeUndefined();
    });

    it.each(['cancelled', 'fallbackRequested'] as const)('should close the camera without importing when it emits %s', async (event) => {
      const camera = await open('Scan recipe', CameraCaptureStubComponent);

      camera[event].emit();
      await settle();

      expect(importFromPhotos).not.toHaveBeenCalled();
      expect(find(CameraCaptureStubComponent)).toBeUndefined();
    });

    it('should show the scanned ingredients until they are dismissed', async () => {
      const ingredients = [{ name: 'Tomato' }] as RecognizedIngredient[];
      const scanner = await open('Scan ingredients', IngredientScannerStubComponent);

      scanner.ingredientsConfirmed.emit(ingredients);
      await settle();

      const toast = find(IngredientsToastComponent);
      expect(toast?.ingredients()).toEqual(ingredients);
      expect(find(IngredientScannerStubComponent)).toBeUndefined();

      toast?.dismissed.emit();
      await settle();
      expect(find(IngredientsToastComponent)).toBeUndefined();
    });

    it('should close the scanner without ingredients when it is cancelled', async () => {
      const scanner = await open('Scan ingredients', IngredientScannerStubComponent);

      scanner.cancelled.emit();
      await settle();

      expect(find(IngredientScannerStubComponent)).toBeUndefined();
      expect(find(IngredientsToastComponent)).toBeUndefined();
    });

    it('should clear the saved recipe and open the section when another recipe is imported', async () => {
      component.extractedRecipe.set(recipe);
      component.saveSuccess.set(recipe.title);
      toggle().click();
      await settle();
      expect(isExpanded()).toBe(false);

      fixture.nativeElement.querySelector('.save-success button').click();
      await settle();

      expect(component.extractedRecipe()).toBeNull();
      expect(component.saveSuccess()).toBeNull();
      expect(isExpanded()).toBe(true);
    });
  });
});
