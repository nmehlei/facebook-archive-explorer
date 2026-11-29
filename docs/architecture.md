# Architecture

```mermaid
flowchart LR
  D["Meta downloads<br/>(ZIPs or folders, read-only)"]
  B["Browser on 127.0.0.1<br/>guide page (Next.js, embedded)"]
  B <-->|"token"| W["Web: LocalOnly → SecurityHeaders → token → API"]
  W --> I
  subgraph Exe["facebook-archive-explorer"]
    S["DownloadSet<br/>safe reading, CRC check"]
    R["RegularReader<br/>E2eeReader"]
    M["Merger"]
    I["Importer<br/>copy, rebuild, commit"]
  end
  subgraph C["Capsule"]
    O["originals/"]
    Dt["data/ + media/"]
    H["checksums.sha256"]
  end
  D --> S --> I --> O
  O --> S --> R --> M --> I --> Dt
  I --> H
  C --> E["Exporter: verified copy"]
  Dt --> X["IndexBuilder<br/>SQLite + FTS5 in the user cache"]
  X --> Q["Queries"] --> W
  Dt -->|"media/ only, passive types inline"| F["MediaFiles"] --> W
```

- An import copies the files into `originals/`, then rebuilds `data/` and `media/` from **all** originals into a
  staging folder and swaps it in. Writing `capsule.json` is the commit point; an interrupted change is undone or
  completed when the capsule is next opened.
- Rebuilding verifies every original first: reading a damaged one would silently drop messages.
- Nothing is extracted under a name from a ZIP; attachments are stored under their SHA-256.
- The page can list folders and write copies, so every API call needs the token of the current start. Long work is
  one background job at a time; the capsule is locked only while it runs.

- **Viewer.** The search index is a cache, never part of the capsule: it lives in the user's cache folder under the
  capsule's id and is rebuilt whenever the capsule's generation (or the index schema) changes. The viewer reads
  without taking the capsule's lock; while an import, copy or check runs, read calls answer 409. Search text is
  turned into quoted prefix terms, so it is never interpreted as search syntax. Media is served only from the
  capsule's `media/`, resolved through symbolic links; images, video and audio are shown, everything else
  (HTML, SVG, …) is a download. Media calls need the token too, so the page fetches them and shows them from
  `blob:` addresses.

**Capsule kit.** `ci/build-kit.sh` packs the committed source, all NuGet and npm packages for every platform, the
builds and rebuild instructions; the release workflow proves with `ci/verify-kit.sh` that it builds without a
network. The app only copies a kit the user downloaded into `app/`, after comparing it with `SHA256SUMS`.

Still to come: showcase screenshots and the first release. See
[the design](superpowers/specs/2026-11-26-facebook-archive-explorer-design.md).
