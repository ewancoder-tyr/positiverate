import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { SCHOOL } from 'ui';
import { FLY_CANVAS, paintFly } from './components/fly-canvas';
import { FlyView, flyView } from './components/fly-view';
import { LiveService } from './live.service';
import { SyllabusService } from './syllabus.service';

/**
 * The overlay: the in-flight view floating over the sim. Every browser can float a video, so the view is drawn on a canvas
 * and streamed into one. The video lives in the app shell, not in a page, so the picture survives navigation.
 */
@Injectable({ providedIn: 'root' })
export class FlyPipService {
  private readonly live = inject(LiveService);
  private readonly syllabus = inject(SyllabusService);

  readonly on = signal(false);
  /** Firefox doesn't report it, so there it stays false. */
  readonly floating = signal(false);
  readonly problem = signal<string | null>(null);
  /** False where the page can't float the video itself, and the student presses the browser's button on it. */
  readonly canAsk = typeof document !== 'undefined' && !!document.pictureInPictureEnabled;

  /** Shown while nothing is being recorded. A recording in progress wins. */
  private readonly lessonId = signal<string | undefined>(undefined);
  private video?: HTMLVideoElement;
  private canvas?: HTMLCanvasElement;
  private stream?: MediaStream;
  private audio?: AudioContext;

  private readonly exerciseId = computed(() => this.live.state()?.attempt?.exerciseId ?? this.lessonId());
  private readonly title = computed(() => this.syllabus.exerciseById(this.exerciseId() ?? '')?.title ?? SCHOOL);
  private readonly view = computed(() => {
    const spec = this.syllabus.spec(this.exerciseId() ?? '');
    return spec ? flyView(spec, this.live.state()?.attempt) : null;
  });

  constructor() {
    // Redrawn when what it shows changes, not on a timer, so it keeps up in a tab that is behind the sim.
    effect(() => {
      const view = this.view();
      const title = this.title();
      if (this.on()) untracked(() => this.paint(view, title));
    });
  }

  attach(video: HTMLVideoElement): void {
    this.video = video;
    video.addEventListener('enterpictureinpicture', () => this.floating.set(true));
    // Closing the floating window is how the student says they are done with it.
    video.addEventListener('leavepictureinpicture', () => this.close());
  }

  /** Floats the picture where the browser lets a page ask. Must be called from a click. */
  async open(lessonId?: string): Promise<void> {
    const video = this.video;
    if (!video) return;
    this.problem.set(null);
    this.lessonId.set(lessonId);
    try {
      if (!this.stream) {
        this.canvas = Object.assign(document.createElement('canvas'), FLY_CANVAS);
        this.stream = this.canvas.captureStream();
        this.addSilence(this.stream);
        video.srcObject = this.stream;
      }
      this.on.set(true);
      this.paint(this.view(), this.title());
      await video.play();
      if (this.canAsk && document.pictureInPictureElement !== video) await video.requestPictureInPicture();
    } catch (e) {
      this.problem.set(`The browser didn’t float it by itself (${(e as Error).message}). Use the picture-in-picture button on the video.`);
    }
  }

  /** For a picture that outlives the lesson page it began on. */
  show(lessonId: string | undefined): void {
    this.lessonId.set(lessonId);
  }

  close(): void {
    this.on.set(false);
    this.floating.set(false);
    if (typeof document !== 'undefined' && this.video && document.pictureInPictureElement === this.video) void document.exitPictureInPicture();
    this.stream?.getTracks().forEach((t) => t.stop());
    this.stream = undefined;
    void this.audio?.close();
    this.audio = undefined;
    if (this.video) this.video.srcObject = null;
  }

  /** Firefox hides its picture-in-picture button on a video with no sound track, so the picture carries a silent one. */
  private addSilence(stream: MediaStream): void {
    try {
      this.audio = new AudioContext();
      const silence = this.audio.createMediaStreamDestination();
      stream.addTrack(silence.stream.getAudioTracks()[0]);
    } catch {
      // The right-click menu still offers picture-in-picture.
    }
  }

  private paint(view: FlyView | null, title: string): void {
    const ctx = this.canvas?.getContext('2d');
    if (ctx) paintFly(ctx, view, title);
  }
}
