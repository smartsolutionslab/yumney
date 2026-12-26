import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { createRestartableTimeout } from './restartable-timeout';

@Component({ template: '' })
class HostComponent {
  readonly callback = vi.fn();
  readonly timeout = createRestartableTimeout(1000, this.callback);
}

describe('createRestartableTimeout', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(() => {
    vi.useFakeTimers();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('should not run the callback when it was never started', () => {
    vi.advanceTimersByTime(5000);

    expect(host.callback).not.toHaveBeenCalled();
  });

  it('should run the callback once when the time has passed', () => {
    host.timeout.start();

    vi.advanceTimersByTime(999);
    expect(host.callback).not.toHaveBeenCalled();
    vi.advanceTimersByTime(5000);
    expect(host.callback).toHaveBeenCalledTimes(1);
  });

  it('should count from the latest start when it is started again', () => {
    host.timeout.start();
    vi.advanceTimersByTime(600);
    host.timeout.start();

    vi.advanceTimersByTime(999);
    expect(host.callback).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(host.callback).toHaveBeenCalledTimes(1);
  });

  it('should not run the callback when the component is destroyed first', () => {
    host.timeout.start();

    fixture.destroy();
    vi.advanceTimersByTime(5000);

    expect(host.callback).not.toHaveBeenCalled();
  });
});
