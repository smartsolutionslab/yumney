import { Injectable } from '@angular/core';
import { ActivatedRouteSnapshot, BaseRouteReuseStrategy } from '@angular/router';

/**
 * Creates a page anew when its path parameters change. Angular would keep the
 * component, so going from one recipe straight to another (e.g. by tapping a
 * suggestion in the chat) changed the URL but still showed the first recipe.
 */
@Injectable()
export class ParamRouteReuseStrategy extends BaseRouteReuseStrategy {
  override shouldReuseRoute(future: ActivatedRouteSnapshot, current: ActivatedRouteSnapshot): boolean {
    return (
      super.shouldReuseRoute(future, current) && Object.keys(future.params).every((name) => future.params[name] === current.params[name])
    );
  }
}
