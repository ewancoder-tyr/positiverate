---
paths:
  - "src/PositiveRate.Courses/**"
  - "src/PositiveRate.Publishing/**"
  - "src/PositiveRate.Publish/**"
  - "src/PositiveRate.Server/Courses/**"
  - "src/PositiveRate.Server/CourseInstall/**"
  - "src/PositiveRate.Server/Catalog/**"
  - "tests/PositiveRate.Courses.Tests/**"
  - "tests/PositiveRate.Publishing.Tests/**"
  - "tests/PositiveRate.Publish.Tests/**"
---

# Reading, installing, and publishing courses

## A course is a stranger's

- `CourseReader.Read` is the one way to read a course folder. Whatever is wrong refuses that course with a reason; it never throws at the caller and never stops the school.
- `CoursePackage` opens every file through `CourseText` and takes ids through `CourseIds`. Numbers that grade badly are refused by `SpecValidator`. A new way a course can be wrong gets a case in `CoursePackageTests`.
- **Raise `CourseFormat.Current`** with any change that lets a course hold something an earlier school could not read: a new file, property, kind of check, or block. A new manifest property also gets its line in `CourseFormat.Needed`.
- A file `CoursePackage` learns to read gets its line in `CourseLayout`.
- `CourseVariables` writes a course's variables into its files as text before anything reads them, so the grader and the pages only see plain numbers.

## One kind of course

- Never tell "the school's own" from "added" courses in code, the API, or a page. Ours are folders like any other and can be exported, replaced, and removed.
- The main folder and the extra folder are equal; they differ only in where a new course is written.
- **The same id in both folders is never settled silently.** The higher version is taught, the other is reported (`CourseLibrary.Duplicate`), and an install of that id is refused until one copy is removed.

## Installing

- `CourseInstaller` is the only thing that writes a course folder or calls `Reload`. Order: checksum, unpack into `.incoming`, read with `CourseReader`, move into place.
- An existing course is replaced only when the caller passes `replace`.
- A removed or replaced course is moved aside (`RemovedCourses`), never deleted on the spot. Only a folder with a `manifest.json` is ever deleted.
- A stored grade is never touched by an install or a removal.
- Archives come from any zip tool on any system. Differences are settled once in `CourseArchive`; what systems add is one list, `CourseJunk`. A new tool's oddity gets a hand-written archive in `CourseArchiveTests`, and every safety refusal stays.

## The catalog client (`Server/Catalog/`)

The only place the server calls out to the internet.

- Never ask the catalog at start, or from any request but the catalog's own endpoints. A catalog that is away costs the school nothing.
- Never take an address, checksum, or version from the page: only the course's id.
- An archive is fetched only from the index's own scheme, host, and port (https, or http on this computer). No redirects.
- A catalog fault is a `CatalogException` (502) with a sentence for the student. An unreadable catalog is a state of `GET /api/catalog`, never an error.
- A new way the catalog can be wrong gets a case in `CatalogTests`.

## Publishing (`PositiveRate.Publishing`)

- It knows no console, person, or checkout, so an upload server can call the same `CoursePublisher`. What differs between hosts comes in as arguments or through `ILineSpeaker`.
- What is wrong with a course comes back as a `PublishResult`, never as an exception.
- It keeps the course's voices as they are and writes only `voice-fallback/`. Every prompt of the course gets fallback audio whatever the voices say.
- Raise `CatalogIndex.Current` only when an earlier school could no longer read the index.
