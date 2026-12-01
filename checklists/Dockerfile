# Two stages: build the app with Node, then serve the static files with nginx. The final image holds only nginx
# and the built files, no Node and no source code.

# --- Stage 1: build ---
FROM node:26-slim AS build
WORKDIR /app

# Dependencies first, from the manifest files alone, so Docker reinstalls them only when these change.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npx ng build

# --- Stage 2: serve ---
FROM nginx:1.29-alpine
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/checklists/browser /usr/share/nginx/html
EXPOSE 80
