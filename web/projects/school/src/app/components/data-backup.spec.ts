import { describe, expect, it } from 'vitest';
import { diskSize } from './data-backup';

describe('diskSize', () => {
  it('says a size in the unit that fits it', () => {
    expect(diskSize(200)).toBe('1 KB');
    expect(diskSize(872_000)).toBe('872 KB');
    expect(diskSize(3_140_000)).toBe('3.1 MB');
    expect(diskSize(332_000_000)).toBe('332 MB');
    expect(diskSize(2_460_000_000)).toBe('2.5 GB');
  });
});
