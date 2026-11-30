import { LEVELS, TOP_LEVEL } from '../mastery';
import { FlyView } from './fly-view';

/** The picture's size. Browsers that can only float a video keep its shape, so it is fixed. */
export const FLY_CANVAS = { width: 800, height: 480 };

const PAD = 28;
const SANS = "'B612', system-ui, sans-serif";
const MONO = "'B612 Mono', ui-monospace, monospace";

/** Wraps text to the width, ending the last line allowed with an ellipsis. */
function wrap(ctx: CanvasRenderingContext2D, text: string, width: number, maxLines: number): string[] {
  const lines: string[] = [];
  let line = '';
  for (const word of text.split(/\s+/)) {
    const longer = line ? `${line} ${word}` : word;
    if (ctx.measureText(longer).width <= width || !line) line = longer;
    else {
      lines.push(line);
      line = word;
    }
  }
  if (line) lines.push(line);
  if (lines.length > maxLines) {
    lines.length = maxLines;
    lines[maxLines - 1] = `${lines[maxLines - 1].replace(/\s+\S*$/, '')}…`;
  }
  return lines;
}

/**
 * The in-flight view as a picture, for browsers whose picture-in-picture only takes a video.
 * Shows the same step, targets, and hold time as the page, without the theory.
 */
export function paintFly(ctx: CanvasRenderingContext2D, view: FlyView | null, title: string): void {
  const targets = view?.targets ?? { goals: [], live: false };
  const { width, height } = FLY_CANVAS;
  const css = getComputedStyle(document.documentElement);
  const color = (name: string, fallback: string) => css.getPropertyValue(name).trim() || fallback;
  const text = color('--text', '#e8eef1');
  const muted = color('--muted', '#9aabb6');
  const amber = color('--amber', '#f4b942');
  const green = color('--green', '#4fc98f');
  const red = color('--red', '#ff6464');
  const line = color('--line', '#2a3640');
  const inner = width - 2 * PAD;

  ctx.fillStyle = color('--bg', '#0c1115');
  ctx.fillRect(0, 0, width, height);
  ctx.textBaseline = 'top';
  ctx.textAlign = 'left';

  // The level flown for, top right: the heading line gives way to it. A level above 1 is flown only once the lesson is passed,
  // so it is always optional, and the tag says so.
  let heading = inner;
  if (view?.level) {
    const tag = `OPTIONAL · LEVEL ${view.level} · ${LEVELS[view.level]?.title.toUpperCase() ?? ''}`;
    ctx.font = `700 15px ${SANS}`;
    const tagWidth = ctx.measureText(tag).width + 16;
    const sky = view.level >= TOP_LEVEL ? amber : color('--sky', '#74c6ea');
    ctx.strokeStyle = sky;
    ctx.lineWidth = 1.5;
    ctx.strokeRect(width - PAD - tagWidth, 13, tagWidth, 26);
    ctx.fillStyle = sky;
    ctx.textAlign = 'right';
    ctx.fillText(tag, width - PAD - 8, 19);
    ctx.textAlign = 'left';
    heading = inner - tagWidth - 12;
  }

  ctx.font = `15px ${SANS}`;
  ctx.fillStyle = muted;
  ctx.fillText((view ? `${title} · ${view.place}` : title).toUpperCase(), PAD, 20, heading);

  if (!view) {
    ctx.font = `26px ${SANS}`;
    ctx.fillStyle = text;
    ctx.fillText('No exercise is being recorded.', PAD, 60, inner);
    return;
  }

  let y = 48;
  ctx.font = `700 28px ${SANS}`;
  ctx.fillStyle = amber;
  for (const l of wrap(ctx, view.say, inner, targets.goals.length > 4 ? 2 : 3)) {
    ctx.fillText(l, PAD, y);
    y += 36;
  }
  y += 10;

  // The rows share what is left above the hold bar, so a step with many targets still fits.
  const bottom = height - (view.next ? 92 : 62);
  const row = Math.min(62, (bottom - y) / Math.max(1, targets.goals.length));
  const big = Math.max(17, Math.min(24, row * 0.4));
  for (const g of targets.goals) {
    ctx.font = `700 ${big}px ${SANS}`;
    ctx.fillStyle = !targets.live ? muted : g.noted ? amber : g.met ? green : red;
    ctx.fillText(!targets.live ? '·' : g.met ? '✓' : '✗', PAD, y);

    ctx.font = `${big}px ${SANS}`;
    ctx.fillStyle = text;
    // A line of text with no reading beside it has the whole width.
    ctx.fillText(g.label, PAD + 28, y, g.actual || g.offset !== undefined ? inner * 0.5 : inner - 28);
    ctx.font = `700 ${big}px ${MONO}`;
    ctx.textAlign = 'right';
    ctx.fillStyle = !targets.live || (g.met && !g.noted) ? text : g.noted ? amber : red;
    ctx.fillText(g.actual, width - PAD, y);
    ctx.textAlign = 'left';
    ctx.font = `${Math.max(13, big * 0.62)}px ${SANS}`;
    ctx.fillStyle = muted;
    ctx.fillText(g.target, PAD + 28, y + big * 1.25, inner * 0.6);

    if (g.offset !== undefined) {
      // The middle half of the track is the margin. The needle stops at the ends when the reading is far out.
      const w = inner * 0.3;
      const x = width - PAD - w;
      const gy = y + big * 1.25 + 7;
      ctx.fillStyle = line;
      ctx.fillRect(x, gy, w, 5);
      ctx.fillStyle = green;
      ctx.globalAlpha = 0.45;
      ctx.fillRect(x + w / 4, gy, w / 2, 5);
      ctx.globalAlpha = 1;
      ctx.fillStyle = g.met ? text : red;
      ctx.fillRect(x + w / 2 + (Math.max(-2, Math.min(2, g.offset)) * w) / 4 - 2, gy - 5, 4, 15);
    }
    y += row;
  }

  if (targets.percent !== undefined) {
    const by = height - (view.next ? 84 : 54);
    ctx.fillStyle = line;
    ctx.fillRect(PAD, by, inner, 8);
    ctx.fillStyle = amber;
    ctx.fillRect(PAD, by, (inner * targets.percent) / 100, 8);
  }
  if (targets.text) {
    ctx.font = `16px ${MONO}`;
    ctx.fillStyle = muted;
    ctx.fillText(wrap(ctx, targets.text, inner, 1)[0], PAD, height - (view.next ? 68 : 38));
  }
  if (view.next) {
    ctx.font = `16px ${SANS}`;
    ctx.fillStyle = muted;
    ctx.fillText(wrap(ctx, `Next: ${view.next}`, inner, 1)[0], PAD, height - 36);
  }
}
