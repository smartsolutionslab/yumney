import '@angular/compiler';
// zone.js stays loaded in tests only, for fakeAsync/tick. Change detection
// itself runs zoneless, the same as in the apps.
import '@analogjs/vitest-angular/setup-zone';

import { NgModule, provideZonelessChangeDetection } from '@angular/core';
import { BrowserTestingModule, platformBrowserTesting } from '@angular/platform-browser/testing';
import { getTestBed } from '@angular/core/testing';

@NgModule({ providers: [provideZonelessChangeDetection()] })
class ZonelessTestingModule {}

getTestBed().initTestEnvironment([BrowserTestingModule, ZonelessTestingModule], platformBrowserTesting());
