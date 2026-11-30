# The public website of Positive Rate as one image: the prerendered site, and the small host that serves it,
# the API, and the catalog. Three stages: build the site with Node, build the host with the .NET SDK, and
# keep only the .NET runtime with the built files. No Node, no SDK, and no source code in the final image.
#
# The build context is the repository's root (see compose.yml), cut down by Dockerfile.dockerignore to the
# few files named below: nothing of the school's data, tools, voice, releases, or its web app is needed.
# Of the web workspace only the site (web/projects/site) and the library it shares with the school
# (web/projects/ui) are copied; angular.json also names the school's project, which this build never opens.

# --- Stage 1: the site ---
FROM node:26-slim AS web
WORKDIR /web

# Dependencies first, from the manifest files alone, so docker reinstalls them only when these change.
# They are the whole workspace's (the school's app shares it), which is more than the site needs.
COPY web/package.json web/package-lock.json ./
RUN npm ci

COPY web/angular.json web/tsconfig.json ./
COPY web/projects/ui ./projects/ui
COPY web/projects/site ./projects/site
# The Download page shows the changelog, read from the repository's root (web/projects/site/src/app/changelog.ts).
COPY CHANGELOG.md /CHANGELOG.md
# `ng build site`, then the list of the licences of what the site is built with, copied beside the pages.
RUN npm run build:site

# --- Stage 2: the host ---
# The tag follows the SDK in global.json (11.0.x).
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS host
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/PositiveRate.Site src/PositiveRate.Site

# What /api/health answers as the version: the pipeline passes the commit it builds.
# (Not named VERSION: the build would read that as the project's Version, which must be a number.)
ARG SITE_VERSION=dev
RUN dotnet publish src/PositiveRate.Site -c Release -o /out --nologo \
    -p:InformationalVersion=$SITE_VERSION -p:IncludeSourceRevisionInInformationalVersion=false

# --- Stage 3: what runs ---
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=host /out ./
COPY --from=web /web/dist/site/browser ./web

# The catalog, the downloads, and the reports are folders mounted here (compose.yml). The folders exist so the host starts
# without them. The reports folder is the one the host writes to, so it belongs to the user the host runs as.
RUN mkdir /catalog /downloads /reports && chown $APP_UID /reports

# Where the host listens and what it serves, in the container. All of it is configuration (appsettings.json
# holds the values for a checkout), so compose or `docker run -e` can say otherwise. It is `Urls` and not
# ASPNETCORE_URLS because appsettings.json sets Urls, and only the plain name is read after that file.
ENV Urls=http://+:8080 \
    Site__WebRoot=/app/web \
    Site__CatalogDir=/catalog \
    Site__DownloadsDir=/downloads \
    Site__ReportsDir=/reports
EXPOSE 8080

# The image's unprivileged user: the host only reads files, and writes only the reports it is sent.
USER $APP_UID
ENTRYPOINT ["dotnet", "PositiveRate.Site.dll"]
