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
```

- An import copies the files into `originals/`, then rebuilds `data/` and `media/` from **all** originals into a
  staging folder and swaps it in. Writing `capsule.json` is the commit point; an interrupted change is undone or
  completed when the capsule is next opened.
- Rebuilding verifies every original first: reading a damaged one would silently drop messages.
- Nothing is extracted under a name from a ZIP; attachments are stored under their SHA-256.
- The page can list folders and write copies, so every API call needs the token of the current start. Long work is
  one background job at a time; the capsule is locked only while it runs.

Still to come: viewer with search and timeline, capsule kit, showcase screenshots and releases. See
[the design](superpowers/specs/2026-11-26-facebook-archive-explorer-design.md).
