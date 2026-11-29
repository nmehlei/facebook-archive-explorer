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

## Keeping it readable: the capsule kit

Your capsule's chats are plain JSON, but you will want the program too. Each release has a **capsule kit**: ready-made
builds for macOS, Windows and Linux, the source, a copy of every dependency and instructions to build it again
without the internet. Download the file ending in `-capsule-kit.zip` and `SHA256SUMS` of the same release into one
folder, then add the kit in the setup guide (or with the `kit` command). It is checked against the list, which finds a
damaged download; to check who made it, verify the list's signature (`SHA256SUMS.sigstore.json`, with cosign). It is
kept in the capsule's `app/` folder and is part of every verified copy. Not included: the .NET SDK and Node.js.

## Without the page

| Command | What it does |
| --- | --- |
| `import <zip\|folder>… --capsule <dir>` | Add downloads to a capsule |
| `kit <kit.zip> --capsule <dir>` | Keep the program itself in the capsule |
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
ci/build-kit.sh 0.0.0-dev artifacts artifacts/kit            # capsule kit from the committed state and builds
```

## License

[MIT](LICENSE)

## Emoji

Shown with your computer's emoji font. Old private-use codes and the typed smileys Facebook converted are drawn as
emoji; the capsule keeps the original text. The code table comes from
[iamcal/emoji-data](https://github.com/iamcal/emoji-data) (MIT, `src/web/lib/emoji-table.LICENSE`).
