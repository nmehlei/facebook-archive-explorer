# Facebook Archive Explorer

A time capsule for your Facebook chats: kept on your own computer, readable without Facebook, without your
account and without the internet. The counterpart of
[whatsapp-archive-explorer](https://github.com/nmehlei/whatsapp-archive-explorer).

> [!WARNING]
> **Early state.** Only the command line that builds and checks the capsule exists; there is no chat viewer yet.
> It has not been checked against a real Facebook download, and support for the encrypted-chats download is
> provisional. Your downloads are always kept unchanged, so a later version can read them again.

Not affiliated with, endorsed or sponsored by Meta Platforms, Inc.

## 1. Get your data from Meta

Menu names move around and are **not yet verified**; look for the closest match.

1. **Regular download:** Accounts Center → Your information and permissions → Export your information → Create
   export. Choose format **JSON**, date range **All time**, the **highest media quality** and **all
   categories**.
2. **End-to-end encrypted chats are separate:** in Messenger, Privacy & safety → End-to-end encrypted chats →
   Message storage → download (reportedly on a computer only).
3. When a download is ready, **save every part right away**; the links expire (reportedly after four days).
4. Keep the files as they are. Do not unpack or rename them.

## 2. Put it into a capsule

```sh
facebook-archive-explorer import ~/Downloads/facebook-*.zip ~/Downloads/messages.zip --capsule ~/FacebookCapsule
```

Import the encrypted-chats download and later downloads the same way. Importing only ever adds: a message you
deleted before a newer download stays in the capsule. The report tells you how many chats, messages and
attachments are in it and how many attachments are missing.

## 3. Keep it

```sh
facebook-archive-explorer export ~/FacebookCapsule /Volumes/Backup/FacebookCapsule   # verified second copy
facebook-archive-explorer check /Volumes/Backup/FacebookCapsule                      # now and then
```

> [!IMPORTANT]
> A capsule is an **unencrypted** copy of your private chats. Keep it on an encrypted disk (FileVault,
> BitLocker, LUKS), not in a shared or cloud-synced folder, and keep the recovery keys safe.

How the capsule is built is described in the `FORMAT.md` inside every capsule.

## Other commands

| Command | What it does |
| --- | --- |
| `reread <capsule>` | Read the kept downloads again, e.g. with a newer version |
| `shape <zip>… --out report.txt` | Field names, types and counts of a download, no content. For fixing the reader. Read it before sharing |

## Privacy

No network access, no telemetry. Your downloads are never changed. Output shows counts and the folders you
typed, never names or messages. Never attach downloads, capsules or logs with real data to an issue.

## Building

Requires the .NET 10 SDK.

```sh
dotnet test facebook-archive-explorer.slnx
dotnet run --project src/DemoArchive -- ./demo-download     # invented downloads to try it with
dotnet publish src/Explorer -c Release -r osx-arm64 -o artifacts/osx-arm64   # Intel Mac: osx-x64
```

## License

[MIT](LICENSE)
