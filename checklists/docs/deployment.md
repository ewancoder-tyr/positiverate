# Deployment

The app is static files behind nginx, in one image: `Dockerfile` builds it with Node and keeps only nginx and the built files; `deploy/nginx.conf` serves them. It keeps nothing on the server.

## As part of the Positive Rate repository

**Every push to `main` deploys it**, together with the school's website. Nothing is deployed from a working tree.

In `../.github/workflows/deploy.yml`:

1. `check-checklists` runs `npm ci` and `npm run check` here. A pull request stops after this.
2. `build` builds this folder into `ghcr.io/<owner>/checklists-web`, tagged `sha-main-<commit>`.
3. `deploy` tells the server which commit to run. The server checks the repository out and runs `../compose.yml` with `TAG` set to that tag; the service `checklists` there is this app.

The reverse proxy in front terminates HTTPS and reaches the app as `http://checklists:80` on the `typingrealm` network. No port is published on the host.

### Before the first deployment

- DNS for `checklists.typingrealm.org`, and a route in the reverse proxy from that host to `http://checklists:80`.
- The server must be able to pull `checklists-web`: a new package in the container registry starts private.

Until the image can be pulled, `compose.yml` fails as a whole and the school's website is not replaced either.

## Trying the image

```
docker build -t checklists-web .
docker run --rm -p 4313:80 checklists-web
```

Then http://localhost:4313. To try the production build without Docker: `npm run build && node dev/serve.mjs`.

## Moving to its own repository

Nothing here imports from outside this folder, so the move is a copy and the deployment files below.

1. Copy this folder to the root of a new repository, with its history if wanted: `git subtree split --prefix=checklists -b checklists-only` in the old repository, then pull that branch into the new one.
2. Add `LICENSE` (already here), and the `split` skill from the old repository's `.claude/skills/`, with its checks replaced by `npm run check`.
3. Add `compose.yml` at the root:

   ```yaml
   networks:
     default:
       name: typingrealm
       external: true

   services:
     checklists:
       image: ghcr.io/ewancoder-tyr/checklists-web:${TAG:?}
       build: .
       container_name: checklists
       restart: unless-stopped
   ```

4. Add `.github/workflows/deploy.yml`: the old repository's workflow with only the `check-checklists` job (without its `working-directory`), a `build` job that needs it, runs on pushes only, and builds the one image `checklists-web` from context `.`, and the `deploy` job with `script: checklists prod ${{ github.sha }}`.
5. On the server, set up the `checklists` deployment command and the repository's checkout as for the other sites, and give the new repository the `SSH_*` secrets.
6. In the old repository, remove this folder, the `check-checklists` job and the `checklists-web` image from its workflow, and the `checklists` service from its `compose.yml`. Deploy the new repository first: the container's name is the same, so the old deployment must have let go of it (`docker rm -f checklists`) before the new one starts.
7. Update this document and `CLAUDE.md`: the commands no longer say "in this folder", and the rules on commits come from here.
