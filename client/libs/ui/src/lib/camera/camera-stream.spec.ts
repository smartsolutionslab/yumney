import { Component, ElementRef, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CameraService } from '@yumney/shared/models';
import { of, Subject, throwError } from 'rxjs';
import { createCameraStream } from './camera-stream';

const liveStream = {} as MediaStream;

const cameraMock = {
  cameraSupported: signal(true),
  openCamera: vi.fn(),
  stopCamera: vi.fn(),
};

@Component({ template: '' })
class HostComponent {
  readonly video = { srcObject: null as unknown, play: vi.fn().mockResolvedValue(undefined) };
  readonly unavailable = vi.fn();
  readonly stream = createCameraStream({
    video: signal(new ElementRef(this.video as unknown as HTMLVideoElement)),
    errorKeys: { notSupported: 'not-supported', permissionDenied: 'denied' },
    onUnavailable: this.unavailable,
  });
}

describe('createCameraStream', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(() => {
    cameraMock.cameraSupported.set(true);
    cameraMock.openCamera.mockReset().mockReturnValue(of(liveStream));
    cameraMock.stopCamera.mockReset();
    TestBed.configureTestingModule({ providers: [{ provide: CameraService, useValue: cameraMock }] });
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
  });

  it('should show the back camera in the video element when started', () => {
    host.stream.start();

    expect(cameraMock.openCamera).toHaveBeenCalledExactlyOnceWith('environment');
    expect(host.video.srcObject).toBe(liveStream);
    expect(host.video.play).toHaveBeenCalled();
    expect(host.stream.isStreaming()).toBe(true);
  });

  it('should keep streaming when the browser blocks autoplay', async () => {
    host.video.play.mockRejectedValue(new Error('blocked'));

    host.stream.start();
    await Promise.resolve();

    expect(host.stream.isStreaming()).toBe(true);
    expect(host.stream.error()).toBeNull();
  });

  it('should report an error and not open the camera when there is none', () => {
    cameraMock.cameraSupported.set(false);

    host.stream.start();

    expect(cameraMock.openCamera).not.toHaveBeenCalled();
    expect(host.stream.error()).toBe('not-supported');
    expect(host.unavailable).toHaveBeenCalledTimes(1);
  });

  it('should report an error when the user denies access', () => {
    cameraMock.openCamera.mockReturnValue(throwError(() => new Error('denied')));

    host.stream.start();

    expect(host.stream.error()).toBe('denied');
    expect(host.stream.isStreaming()).toBe(false);
    expect(host.unavailable).toHaveBeenCalledTimes(1);
  });

  it('should switch between both cameras and clear the last error', () => {
    host.stream.start();
    host.stream.error.set('something');

    host.stream.toggleFacing();
    expect(cameraMock.openCamera).toHaveBeenLastCalledWith('user');
    expect(host.stream.error()).toBeNull();

    host.stream.toggleFacing();
    expect(cameraMock.openCamera).toHaveBeenLastCalledWith('environment');
  });

  it('should not be streaming while the other camera opens', () => {
    host.stream.start();
    const otherCamera = new Subject<MediaStream>();
    cameraMock.openCamera.mockReturnValue(otherCamera);

    host.stream.toggleFacing();
    expect(host.stream.isStreaming()).toBe(false);

    otherCamera.next(liveStream);
    expect(host.stream.isStreaming()).toBe(true);
  });

  it('should not be streaming when switching the camera fails', () => {
    host.stream.start();
    cameraMock.openCamera.mockReturnValue(throwError(() => new Error('denied')));

    host.stream.toggleFacing();

    expect(host.stream.isStreaming()).toBe(false);
    expect(host.stream.error()).toBe('denied');
  });

  it('should switch the camera off and ignore a late answer when destroyed', () => {
    const late = new Subject<MediaStream>();
    cameraMock.openCamera.mockReturnValue(late);
    host.stream.start();

    fixture.destroy();
    late.next(liveStream);

    expect(cameraMock.stopCamera).toHaveBeenCalled();
    expect(host.video.srcObject).toBeNull();
  });
});
