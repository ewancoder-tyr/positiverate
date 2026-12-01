# Checklists

Aircraft checklists to run on a phone or tablet: https://checklists.typingrealm.org

Install it to the home screen and it works with no network. Pick an aircraft and a checklist, tap a line to mark it, and tap the `i` to read how and why. Finishing a list opens the next one. Marks stay on the device until they are reset.

**Edit** opens any checklist for rewording: lines, lists, groups, what a line reads on each variant. Your version is kept on your device, and Export and Import carry it to another.

The checklists are for simulator use. In a real aircraft use its own POH.

## Development

Node 24 or newer.

```
npm install
npm start        # http://localhost:4310
npm run author   # the same, open to the network, and the editor can save into library/
npm run check    # lint, format check, tests, build
```

- `library/` holds the checklists as JSON: [docs/format.md](docs/format.md).
- How the app behaves on a phone, installed and offline: [docs/design.md](docs/design.md).
- How it is deployed: [docs/deployment.md](docs/deployment.md).

MIT licensed.
