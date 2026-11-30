# Contributing

Bug reports and course fixes are welcome. For anything larger, open an issue first so we can agree on the shape before you write it.

Before a pull request:

```
dotnet test PositiveRate.slnx
cd web && npm run lint && npx ng test --watch=false
```

Keep commits small, each passing the tests on its own, with a message whose body says why and not what. Pull requests are checked by the same workflow that deploys `main`.

A few things that are easy to get wrong:

- The grader's results are pinned by recorded flights. If your change moves a grade on purpose, raise `ExerciseGrader.Version`, regenerate with `UPDATE_SNAPSHOTS=1 dotnet test`, and include the diff.
- A change a pilot would notice gets a line under "Unreleased" in `CHANGELOG.md`.
- Course texts are flight training: FAA terms, sources for limits, no invented numbers.
- No audio, build output, or downloaded tools in git.

[docs/](docs) explains how the pieces fit, and `.claude/rules/` holds the rules each area is built on.
