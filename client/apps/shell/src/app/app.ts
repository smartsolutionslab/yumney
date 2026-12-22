import { Component, ChangeDetectionStrategy, inject, OnInit } from '@angular/core';
import { AppLayoutComponent, CommandFabComponent, ToastHostComponent } from '@yumney/ui';
import { OfflineIndicatorComponent } from './layout/offline-indicator';
import { AppUpdateService } from './app-update.service';

@Component({
  imports: [AppLayoutComponent, CommandFabComponent, OfflineIndicatorComponent, ToastHostComponent],
  selector: 'yn-root',
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App implements OnInit {
  private readonly appUpdate = inject(AppUpdateService);

  ngOnInit(): void {
    this.appUpdate.reloadWhenUpdated();
  }
}
