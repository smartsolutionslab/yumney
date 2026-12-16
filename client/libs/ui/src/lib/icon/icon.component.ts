import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { LucideAngularModule } from 'lucide-angular';

// The only place apps get a Lucide icon from. lucide-angular is not shared
// between the federated apps (a shared package ships all ~1,500 icons), so
// apps must not import it: Angular would compile a second Lucide copy into
// each app, with its own icon registry that provideYumneyIcons() never fills.
// Wrapping it here keeps the one tree-shaken copy inside @yumney/ui.
@Component({
  selector: 'yn-icon',
  imports: [LucideAngularModule],
  template: `<lucide-icon [name]="name()" [size]="size()" />`,
  styles: `
    :host {
      display: inline-flex;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconComponent {
  name = input.required<string>();
  size = input<number | string>(24);
}
