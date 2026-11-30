export interface ReleaseFile {
  file: string;
  size: number;
  sha256: string;
}

export interface Download extends ReleaseFile {
  system: 'linux' | 'windows' | 'macos';
  /** Such as "macOS, Apple silicon". */
  label: string;
  /** Such as "AppImage" or "Folder (zip)". */
  kind: string;
  /** Titles of the courses the download comes with. Empty for the school alone, whose courses are downloaded from its Courses page. */
  courses: string[];
}

/** As packaging/release-list.mjs lists a built release (release.json). */
export interface Release {
  /** As the files name it: 0.1.0-beta. */
  version: string;
  /** As people say it: Beta 0.1. */
  name: string;
  /** YYYY-MM-DD. */
  date: string;
  downloads: Download[];
  /** The source code of the GPL part, which must be offered beside the downloads. */
  sources: ReleaseFile;
}
