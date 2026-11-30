import { Release } from './release-types';

/**
 * The release the Download page offers. A checkout offers none: the pipeline writes the published one here
 * before it builds the site (site/release-page.mjs), from the list the release build made.
 */
export const RELEASE: Release | null = null;
