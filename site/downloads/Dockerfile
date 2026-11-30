# Runs once at every deployment, before the site starts (compose.yml): it mirrors the published release's files
# from GitHub into the folder the site serves as /downloads/. The image holds no download, only the release's
# checksums, so what it fetches is checked against what the pipeline built.
#
# The build context `release` is a folder with the release's SHA256SUMS: release/ after a build, or what the
# pipeline downloads from the release.
FROM alpine:3.22
COPY fetch.sh /fetch.sh
COPY --from=release SHA256SUMS /SHA256SUMS

# Where the release's files are, such as https://github.com/<owner>/<repository>/releases/download/v0.5.0-beta
ARG RELEASE_ADDRESS
ENV RELEASE_ADDRESS=$RELEASE_ADDRESS

# Not root: it only writes into the mounted folder, which belongs to this user on the server.
USER 10001
ENTRYPOINT ["/bin/sh", "/fetch.sh"]
