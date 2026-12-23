import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter, RouteReuseStrategy } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ParamRouteReuseStrategy } from './param-route-reuse-strategy';

@Component({ template: '{{ identifier }}' })
class DetailComponent {
  readonly identifier = inject(ActivatedRoute).snapshot.paramMap.get('identifier');
}

describe('ParamRouteReuseStrategy', () => {
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'recipes', children: [{ path: ':identifier', component: DetailComponent }] }]),
        { provide: RouteReuseStrategy, useClass: ParamRouteReuseStrategy },
      ],
    });
    harness = await RouterTestingHarness.create();
  });

  it('should show the other recipe when only the path parameter changes', async () => {
    await harness.navigateByUrl('/recipes/a');
    await harness.navigateByUrl('/recipes/b');

    expect(harness.routeNativeElement?.textContent).toBe('b');
  });

  it('should keep the page when only the query changes', async () => {
    const before = await harness.navigateByUrl('/recipes/a');
    const after = await harness.navigateByUrl('/recipes/a?tab=notes');

    expect(after).toBe(before);
  });
});
