import { beforeEach, describe, expect, it } from 'vitest';
import { SettingsService } from './settings.service';

describe('SettingsService', () => {
  beforeEach(() => localStorage.clear());

  it('falls back until something is saved, then remembers it across visits', () => {
    expect(new SettingsService().flag('voice', true)).toBe(true);
    new SettingsService().save('voice', false);
    expect(new SettingsService().flag('voice', true)).toBe(false);
  });

  it('keeps a stored number within its limits and ignores nonsense', () => {
    const settings = new SettingsService();
    settings.save('volume', 250);
    expect(settings.number('volume', 20, 0, 100)).toBe(100);
    settings.save('volume', 'loud');
    expect(settings.number('volume', 20, 0, 100)).toBe(20);
  });

  it('forgets everything when cleared', () => {
    const settings = new SettingsService();
    settings.save('voice', false);
    settings.clearAll();
    expect(new SettingsService().flag('voice', true)).toBe(true);
  });
});
