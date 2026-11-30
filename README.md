<p align="center">
  <img src="docs/brand/logo.svg" alt="" width="112" height="112">
</p>

# Archive Explorer

A time capsule for your Facebook chats: kept on your own computer, readable without Facebook, without your
account and without the internet. The counterpart of
[whatsapp-archive-explorer](https://github.com/nmehlei/whatsapp-archive-explorer).

> [!WARNING]
> **Early state.** The regular Facebook download has been tried with one real download: message and attachment
> counts matched. It had no reactions, videos or GIFs, so those are still read as publicly described. The
> encrypted-chats download is **untested**, and Meta's menu names in the guide are unverified. Your downloads are
> always kept unchanged, so a later version can read them again.

Not affiliated with, endorsed or sponsored by Meta Platforms, Inc. Facebook and Messenger are trademarks of Meta
Platforms, Inc.; they are named only to say which downloads this program reads.

## Start

```sh
facebook-archive-explorer
```

Your browser opens a page that leads you through six steps:

1. Request your Facebook download (JSON, all time, highest media quality, all categories).
2. Request your end-to-end encrypted chats, which are a separate download.
3. Save every file when it is ready.
4. Add the files to your **capsule**, a folder that needs neither Facebook nor the internet.
5. Check what arrived: chats, messages per year, missing photos.
6. Make a verified second copy on another disk.

An unpacked download can be added as a folder; other folders are refused. The program only reads your downloads, listens on this computer only, and sends nothing. The links to Meta open
only when you click them; it never asks for your Facebook password. Keep it running while it works, and use the
link it prints in the terminal (it carries a one-time key).

> [!IMPORTANT]
> A capsule is an **unencrypted** copy of your private chats. Keep it on an encrypted disk (FileVault,
> BitLocker, LUKS), not in a shared or cloud-synced folder, and keep the recovery keys safe.

## Reading your chats

Once the capsule holds chats, the page opens on them. Chats are listed under the year of their last message, with a
filter and Private / Groups tabs. A chat reads like a transcript with day headings, photos, videos and files from
the capsule, reactions, calls and unsent messages, and a month-by-month rail on the right that jumps to a month.
There is a search across all chats (from me or others, date range, only with photos or files), a search inside a
chat and a gallery. Links and online files that were shared are shown as saved text and never loaded. If the
download does not say who you are, the page asks once. Videos and sounds load only when you press them.

Private chats and groups look different: a group has two overlapping pictures (a mosaic in the retro look) and
the number of people. The pictures are abstract and generated from the name, so a person always looks the same.

## Two looks

| Modern | Retro |
| --- | --- |
| ![Modern look](docs/screenshots/modern-light.png) | ![Retro look](docs/screenshots/retro-light.png) |

The gear button holds the settings: the look (Modern or Retro, with a small preview of each), light, dark or
automatic, German or English, and the date layout. Both looks work in light and dark and on narrow windows. The
screenshots show invented people. Profile pictures: a download holds only your own, which is shown at the top;
everyone else gets a generated one. The retro look is drawn from memory and uses no Facebook marks.

How the capsule is built is described in the `FORMAT.md` inside every capsule.

## Reading your capsule in ten years

The capsule does not depend on this program. Your chats are plain JSON files, described in the `FORMAT.md` inside
the capsule, and your original Facebook downloads are kept as they came. This program is open source: every
release has ready-made builds for macOS, Windows and Linux, and the source can be built again. For safety, keep
one release build next to your capsule copy. Old builds may stop running on much newer systems, and then the
source, the .NET SDK and Node.js are what is needed.

## Without the page

| Command | What it does |
| --- | --- |
| `import <zip\|folder>… --capsule <dir>` | Add downloads to a capsule |
| `check <capsule>` | Verify every file against its checksum |
| `export <capsule> <target>` | Verified copy of the capsule |
| `reread <capsule>` | Read the kept downloads again, e.g. with a newer version |
| `shape <zip>… --out report.txt` | Field names, types and counts of a download, no content. For fixing the reader. Read it before sharing |

## Privacy

No network access, no telemetry. Your downloads are never changed. Output shows counts and the folders you
typed, never names or messages. Never attach downloads, capsules or logs with real data to an issue.

## Building

Requires the .NET 10 SDK and Node.js 22+.

```sh
dotnet test facebook-archive-explorer.slnx
npm test --prefix src/web
EXPLORER_BIN=<published binary> npm run e2e --prefix src/web   # in a throw-away home folder
dotnet run --project src/DemoArchive -- ./demo-download     # invented downloads to try it with
dotnet publish src/Explorer -c Release -r osx-arm64 -o artifacts/osx-arm64   # Intel Mac: osx-x64
```

## Releases and versions

Every merge to `main` that changes the program is released automatically (routine dependency updates ship with the
next such change, or when the Release workflow is started by hand): [GitVersion](https://gitversion.net)
(5.x, mainline mode, `GitVersion.yml`) picks the number, and the builds for macOS, Windows and Linux are attached to the
[release](https://github.com/nmehlei/facebook-archive-explorer/releases) with `SHA256SUMS`, a signature and build
attestations. A commit message containing `+semver: minor` or `+semver: major` raises the number accordingly. See
[CONTRIBUTING](CONTRIBUTING.md), [SECURITY](SECURITY.md) and the [code of conduct](CODE_OF_CONDUCT.md).

## Downloads: unsigned builds and how to verify them

The builds carry no developer certificate, so macOS (Gatekeeper) and Windows (SmartScreen) may ask you to allow the
program once. On macOS you can also run `xattr -d com.apple.quarantine <file>`. Every release has `SHA256SUMS`, its
keyless signature and build attestations:

```sh
sha256sum -c --ignore-missing SHA256SUMS
cosign verify-blob SHA256SUMS --bundle SHA256SUMS.sigstore.json \
  --certificate-identity-regexp 'https://github.com/nmehlei/facebook-archive-explorer/' \
  --certificate-oidc-issuer https://token.actions.githubusercontent.com
gh attestation verify <downloaded file> --repo nmehlei/facebook-archive-explorer
```

## License

[MIT](LICENSE)

## Emoji

Shown with your computer's emoji font. Old private-use codes and the typed smileys Facebook converted are drawn as
emoji; the capsule keeps the original text. The code table comes from
[iamcal/emoji-data](https://github.com/iamcal/emoji-data) (MIT, `src/web/lib/emoji-table.LICENSE`).
