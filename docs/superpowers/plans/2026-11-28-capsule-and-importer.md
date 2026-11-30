# Capsule and Importer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A command-line tool that puts Meta downloads into a self-describing, verifiable capsule and can copy it to a second disk.

**Architecture:** An import copies the input files unchanged into `originals/`, then rebuilds all of `data/` and `media/` from every original into staging and swaps it in. Rebuilding every time keeps merging deterministic, makes a repeated import a no-op and is the same code as "re-read originals". Nothing is ever extracted by its ZIP entry name: ZIPs are read in place and attachments are written under their SHA-256.

**Tech Stack:** .NET 10 (C#), `System.IO.Compression`, `System.Text.Json`, xUnit 2.9.3. No third-party runtime packages.

**Spec:** `docs/superpowers/specs/2026-11-26-facebook-archive-explorer-design.md`

This is plan 1 of 5 (spec "Build order"). Viewer, guide, capsule kit and showcase/release get their own plans. `export` and `check` are pulled into this plan because the second copy protects data.

## Global Constraints

- `net10.0`, `Nullable` enabled, `TreatWarningsAsErrors` true, file-scoped namespaces, root namespace `FacebookArchive`, assembly `facebook-archive-explorer`.
- Layout: `src/Explorer`, `src/DemoArchive`, `tests/Explorer.Tests`, `ci/`, `docs/`. Solution `facebook-archive-explorer.slnx`.
- No network requests. No telemetry.
- Input downloads are never modified, moved or deleted. Writes go only to the capsule (and the shape report's `--out`).
- Terminal output, reports and error messages hold counts and masked paths only: never names, message text, or names of files inside or of downloads. The capsule and `--out` paths the user typed may be printed.
- Never open the user's real export or capsule. All test data is invented.
- No import ever changes a file in `originals/`. Nothing readable is dropped without being counted.
- Capsule directories are created with owner-only permissions (Unix).
- Commits carry no AI attribution.

## Review Focus

1. Multi-part download imported in separate runs, attachment in part 2 referenced by JSON in part 1 → attachment resolves after the second run (Task 8).
2. Process dies mid-import → next start finds the previous capsule intact, `check` passes (Tasks 7, 8).
3. Truncated or corrupt ZIP (interrupted browser download) → clear error, capsule unchanged (Task 8).
4. `--capsule` points at a non-empty unrelated folder, or capsule and input contain each other → refused, nothing written (Tasks 7, 8).
5. Not enough free disk space → refused before copying (Task 8).

## File Structure

```
src/Explorer/Program.cs                 entry point, command dispatch
src/Explorer/Cli/Commands.cs            parsing and running the commands
src/Explorer/Import/Model.cs            Chat, Message, Attachment, ImportCounts
src/Explorer/Import/Mojibake.cs         text repair
src/Explorer/Import/DownloadSet.cs      ZIPs and folders as one read-only file tree
src/Explorer/Import/RegularReader.cs    "Download your information" JSON
src/Explorer/Import/E2eeReader.cs       encrypted-chat download (provisional)
src/Explorer/Import/Merger.cs           combines chats across imports
src/Explorer/Import/ShapeReport.cs      structure without values
src/Explorer/Capsule/CapsuleStore.cs    layout, manifest, lock, recovery
src/Explorer/Capsule/Checksums.cs       checksums.sha256, check
src/Explorer/Capsule/Importer.cs        add originals, rebuild, commit
src/Explorer/Capsule/DataWriter.cs      data/*.json and report
src/Explorer/Capsule/Exporter.cs        verified copy
src/Explorer/Capsule/FORMAT.md          embedded; written into every capsule
src/DemoArchive/MetaDownloadWriter.cs   fake Meta downloads
```

---

### Task 1: Scaffold, privacy guard, CI

**Files:**
- Create: `facebook-archive-explorer.slnx`, `Directory.Build.props`, `.editorconfig`, `.gitignore`, `LICENSE`, `src/Explorer/{Explorer.csproj,Program.cs}`, `src/DemoArchive/{DemoArchive.csproj,Program.cs}`, `tests/Explorer.Tests/{Explorer.Tests.csproj,CliTests.cs}`, `ci/check-no-private-data.sh`, `.github/workflows/ci.yml`

**Interfaces:**
- Produces: `FacebookArchive.Program.RunAsync(string[] args, TextWriter output, TextWriter error) → Task<int>`; exit codes 0 ok, 1 failed, 2 usage.

Copy the shapes from `~/Dev/Source/NME/whatsapp-archive-explorer` (props, editorconfig, slnx, test csproj, CI with its pinned action SHAs, MIT LICENSE). CI jobs: `guard` and `backend` only.

The guard fails on tracked `.zip .db .sqlite .jpg .jpeg .png .gif .webp .mp4 .m4a .aac .ogg .opus .wav` (except under `docs/screenshots/` and `docs/brand/`), any `message_N.json|html`, any path containing `your_facebook_activity/`, `originals/`, `capsule.json` or `checksums.sha256`. `.gitignore` also ignores `demo-download/`, `*capsule*/` at repo root only, `samples-private/`.

- [ ] **Step 1: Write the failing test** in `CliTests.cs`

```csharp
[Fact]
public async Task Version_PrintsAndSucceeds()
{
    var output = new StringWriter();
    Assert.Equal(0, await Program.RunAsync(["--version"], output, TextWriter.Null));
    Assert.Matches(@"^\d+\.\d+\.\d+", output.ToString().Trim());
}

[Fact]
public async Task UnknownCommand_IsUsageError() =>
    Assert.Equal(2, await Program.RunAsync(["bogus"], TextWriter.Null, TextWriter.Null));
```

- [ ] **Step 2:** `dotnet test` → FAIL (no `Program.RunAsync`).
- [ ] **Step 3:** Create the projects and `RunAsync` handling `--version`, `--help`, and exit 2 otherwise.
- [ ] **Step 4:** `dotnet test` → PASS; `ci/check-no-private-data.sh` → "no private-looking data tracked".
- [ ] **Step 5:** Commit `chore: scaffold repository`.

### Task 2: Text repair

**Files:** Create `src/Explorer/Import/Mojibake.cs`; Test `tests/Explorer.Tests/MojibakeTests.cs`

**Interfaces:** Produces `static string Mojibake.Repair(string s)`.

Rule: if any char is above U+00FF, return unchanged; otherwise take the Latin-1 bytes and decode them as strict UTF-8; if that fails, return unchanged.

- [ ] **Step 1: Failing test**

```csharp
[Theory]
[InlineData("GrÃ¼Ã\u009fe", "Grüße")]
[InlineData("ð\u009f\u0091\u008d", "👍")]
[InlineData("plain ascii", "plain ascii")]
[InlineData("Grüße", "Grüße")]          // already correct: lone Latin-1 bytes are invalid UTF-8
[InlineData("日本 👍", "日本 👍")]          // real Unicode untouched
[InlineData("", "")]
public void Repair(string input, string expected) => Assert.Equal(expected, Mojibake.Repair(input));
```

- [ ] **Step 2:** run → FAIL. **Step 3:** implement with `new UTF8Encoding(false, throwOnInvalidBytes: true)`. **Step 4:** run → PASS.
- [ ] **Step 5:** Commit `feat: repair the export's text encoding`.

### Task 3: Model and download tree

**Files:** Create `src/Explorer/Import/{Model.cs,DownloadSet.cs}`; Test `tests/Explorer.Tests/DownloadSetTests.cs`

**Interfaces — Produces:**

```csharp
public enum SourceKind { Regular, E2ee }
public enum AttachmentKind { Photo, Video, Audio, File, Gif, Sticker }
public sealed record Attachment(AttachmentKind Kind, string Ref, string? MediaPath = null, long Bytes = 0);
public sealed record Share(string? Link, string? Text);
public sealed record Reaction(string Actor, string Emoji);
public sealed record Message(long TimestampMs, string Sender, string? Text, string? Type, bool Unsent,
    int? CallSeconds, Share? Share, IReadOnlyList<Reaction> Reactions, IReadOnlyList<Attachment> Attachments,
    IReadOnlyDictionary<string, JsonElement> Extra);
public sealed record Chat(SourceKind Source, string? Key, string Title, IReadOnlyList<string> Participants,
    string Folder, string BaseDir, IReadOnlyList<Message> Messages);
public sealed class ImportCounts { int UnreadableFiles; int SkippedRecords; int SkippedEntries;
    Dictionary<string,int> UnknownFields; Dictionary<string,int> UnknownTypes; }

public sealed record Entry(string Path, long Length, Func<Stream> Open);   // Path uses '/'
public sealed class DownloadSet : IDisposable
{
    public static DownloadSet Open(IReadOnlyList<string> paths);   // ZIP files and/or folders
    public IReadOnlyList<Entry> Entries { get; }                    // ordinal order
    public Entry? Find(string reference, string baseDir = "");
    public int SkippedEntries { get; }
}
```

`Find`: strip a leading `./`; try `baseDir/reference`, then `reference` exactly, then the single entry ending in `/reference` (none if several differ in length; first if all same length). Reject references with `..`, a leading `/`, or a URI scheme. `Open` throws `InvalidDataException` for a corrupt ZIP. Folder symlinks and entries with `..`, absolute names or `\0` are skipped and counted. Limits: 500,000 entries; an entry stream throws after reading more than its declared length.

- [ ] **Step 1: Failing tests** (build ZIPs in a temp dir with a `TestZip.Create(path, (name, text)...)` helper)

```csharp
[Fact] Union_OfZipAndFolder_ListsAll        // Entries.Count == 2
[Fact] Find_ResolvesInsideWrapperFolder     // entry "wrap/messages/a.txt", Find("messages/a.txt") not null
[Fact] Find_PrefersBaseDir                  // "d/media/x" wins for Find("./media/x", "d")
[Theory] ("../x") ("/etc/passwd") ("https://example.invalid/a.png")  Find_Rejects  // null
[Fact] HostileEntryNames_AreSkippedAndCounted   // "../evil" => SkippedEntries == 1
[Fact] SymlinkInFolder_IsSkipped            // skip test on Windows
[Fact] TruncatedZip_Throws                  // Assert.Throws<InvalidDataException>
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: read ZIP parts and folders as one tree`.

### Task 4: Regular download reader

**Files:** Create `src/Explorer/Import/RegularReader.cs`; Test `tests/Explorer.Tests/RegularReaderTests.cs`

**Interfaces:**
- Consumes: Task 2, 3.
- Produces: `static IEnumerable<Chat> RegularReader.Read(DownloadSet set, ImportCounts counts)`; `static string? RegularReader.ReadOwnerName(DownloadSet set)`; `static bool RegularReader.IsMessageFile(string path)`; `static bool RegularReader.IsHtmlDownload(DownloadSet set)`.

Format:
- Files `…messages/<folder>/<thread>/message_<n>.json` (`<folder>`: inbox, archived_threads, filtered_threads, message_requests, e2ee_cutover, legacy_threads, or any other). `Chat.Key` = `<thread>`; all `message_<n>` files of a thread directory become one `Chat`, messages sorted ascending by timestamp (ties keep file order, files by `n` descending, each file reversed — Meta writes newest first).
- Chat: `participants[].name`, `title`.
- Message: `sender_name`, `timestamp_ms` (required, else skipped and counted), `content`, `type`, `is_unsent`, `call_duration`, `share{link,share_text}`, `reactions[]{reaction,actor}`, `photos|videos|audio_files|files|gifs[]{uri}`, `sticker{uri}`.
- Every other message property goes to `Extra` and is counted in `UnknownFields`. `Type` outside `Generic, Share, Call, Subscribe, Unsubscribe` is counted in `UnknownTypes`.
- Repair every string, including `Extra` strings, URIs and names.
- Owner: `…profile_information/profile_information.json` → `profile_v2.name.full_name`.

- [ ] **Step 1: Failing tests** (fixture: thread `anna_1001` split over `message_1.json` and `message_2.json`)

```csharp
[Fact] SplitThread_IsOneChat_OldestFirst     // one chat, Key=="anna_1001", timestamps 1000,2000,3000
[Fact] Text_Names_AndReactions_AreRepaired   // "GrÃ¼Ã\u009fe" -> "Grüße"; actor too
[Fact] Attachments_CarryKindAndRef           // photos + sticker -> Photo, Sticker, Ref == uri
[Fact] ShareCallUnsent_AreRead
[Fact] UnknownField_IsKeptAndCounted         // Extra["is_geoblocked_for_viewer"], count 1
[Fact] MessageWithoutTimestamp_IsCounted     // SkippedRecords == 1
[Fact] BrokenFile_IsCounted_OthersRead       // UnreadableFiles == 1
[Fact] OwnerName_FromProfile
[Fact] HtmlDownload_IsDetected               // only message_1.html -> true, Read yields nothing
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: read the regular Facebook download`.

### Task 5: Encrypted-chat reader (provisional)

**Files:** Create `src/Explorer/Import/E2eeReader.cs`; Test `tests/Explorer.Tests/E2eeReaderTests.cs`

**Interfaces:** Produces `static IEnumerable<Chat> E2eeReader.Read(DownloadSet set, ImportCounts counts)`; `static bool E2eeReader.Recognises(JsonElement root)`.

Shape (from third-party parsers, unverified; say so in the file's summary comment):
`{ "participants": ["…"], "threadName": "…", "messages": [ { "senderName", "text", "timestamp" (ms), "type", "isUnsent", "media": [{"uri": "./media/x"}], "reactions": [{"actor","reaction"}] } ] }`.
`Recognises`: object with a `messages` array whose first element has `senderName` and `timestamp`. `Key` = null, `BaseDir` = the file's directory. Attachment kind by extension (jpg/jpeg/png/webp/heic → Photo, gif → Gif, mp4/mov/webm → Video, m4a/aac/ogg/opus/mp3/wav → Audio, else File). Participants may be strings or `{name}` objects. No text repair (these files are believed to be real UTF-8). Unknown fields → `Extra` and counted. Timestamps below 1e11 are seconds.

- [ ] **Step 1: Failing tests**

```csharp
[Fact] Reads_Thread_Messages_Media_Reactions
[Fact] Text_IsNotRepaired                    // "Ã¼" stays
[Fact] UnrelatedJson_IsIgnored               // settings.json -> no chat, not counted unreadable
[Fact] RegularMessageFiles_AreNotE2ee
[Fact] SecondsTimestamps_AreConverted
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: provisional reader for the encrypted-chat download`.

### Task 6: Merging

**Files:** Create `src/Explorer/Import/Merger.cs`; Test `tests/Explorer.Tests/MergerTests.cs`

**Interfaces:** Produces `public sealed record MergedChat(string Id, SourceKind Source, string Title, IReadOnlyList<string> Participants, IReadOnlyList<string> Folders, IReadOnlyList<Message> Messages)`; `static IReadOnlyList<MergedChat> Merger.Merge(IReadOnlyList<IReadOnlyList<Chat>> imports)` (oldest import first; attachments already resolved).

Rules:
- Regular chats with equal `Key` are one chat. `Id` = `r:<Key>`.
- E2EE chats have no id: two are one chat only if their participant sets are equal **and** they share at least one identical message. `Id` = `e:` + first 16 hex of SHA-256 of the earliest message's identity and the sorted participants.
- Regular and E2EE are never merged.
- Message identity: sender, timestamp, text, attachment kinds in order. Per identity keep the maximum count found in any one input chat.
- Matched copies: per attachment position take the one with a `MediaPath`, the larger if both; reactions are the union; `Extra` and other fields come from the newest import.
- Title, participants: newest import, participants unioned.

- [ ] **Step 1: Failing tests**

```csharp
[Fact] SameImportTwice_ChangesNothing
[Fact] DeletedLater_IsKept
[Fact] EditedText_KeepsBothVersions
[Fact] UnsentLater_KeepsOriginalAndUnsent
[Fact] IdenticalMessages_KeepTheMaximumCount     // 2 in one, 3 in other -> 3
[Fact] LargerAttachment_Wins_AndPresentBeatsMissing
[Fact] Reactions_AreUnioned
[Fact] SameName_DifferentThreadKey_StaySeparate
[Fact] E2ee_SharedMessage_Merges
[Fact] E2ee_SameNames_NoSharedMessage_StaySeparate
[Fact] Regular_And_E2ee_NeverMerge
```

- [ ] **Step 2:** FAIL. **Step 3:** implement (E2EE grouping is transitive: repeat until no two groups join). **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: merge downloads without losing messages`.

### Task 7: Capsule layout, lock, checksums, recovery

**Files:** Create `src/Explorer/Capsule/{CapsuleStore.cs,Checksums.cs,FORMAT.md}`; Test `tests/Explorer.Tests/CapsuleStoreTests.cs`

**Interfaces — Produces:**

```csharp
public sealed record ImportEntry(string Id, DateTimeOffset AddedUtc, IReadOnlyList<OriginalFile> Files);
public sealed record OriginalFile(string Path, long Bytes, string Sha256);   // Path relative to capsule
public sealed record Manifest(int FormatVersion, Guid CapsuleId, int Generation, IReadOnlyList<ImportEntry> Imports);
public sealed class CapsuleStore : IDisposable
{
    public const int FormatVersion = 1;
    public static CapsuleStore OpenOrCreate(string root);   // lock + recovery
    public static CapsuleStore Open(string root);
    public string Root { get; }
    public Manifest Manifest { get; }
    public void Commit(Manifest next, string stagedDataDir);
}
public sealed class CapsuleException(string message) : Exception(message);
public sealed record CheckResult(IReadOnlyList<string> Damaged, IReadOnlyList<string> Missing, IReadOnlyList<string> Unexpected) { bool Ok; }
public static class Checksums
{
    public const string FileName = "checksums.sha256";      // "<hex>  <path>" sorted by path
    public static string HashFile(string path);
    public static void Write(string root, int generation, IReadOnlyDictionary<string,string> known);
    public static IReadOnlyDictionary<string,string> Read(string root);
    public static CheckResult Check(string root);
}
```

- Create only in a missing or empty folder (ignoring `.DS_Store`, `Thumbs.db`); otherwise `CapsuleException`.
- Lock: `.lock` held with `FileShare.None`; a second open throws `CapsuleException`.
- Newer `FormatVersion` → `CapsuleException` on `OpenOrCreate`; `Check` still works.
- `Commit`: `data` → `data.old`, staged → `data`, write `capsule.json` via temp+rename (commit point), write checksums, delete `data.old`. `data/index.json` holds `generation`.
- Recovery on open: keep whichever of `data`/`data.old` matches `capsule.json`'s generation; delete `.staging/`, and `originals/<id>` not listed in the manifest; if the checksum file's `# generation N` line is older, rewrite it. Hashes already recorded for files in `originals/` and `media/` are carried over, never recomputed.
- `Check` ignores `.lock`, `.staging/`, `.DS_Store`, `Thumbs.db`.
- `FORMAT.md` (embedded resource, written at creation) describes layout, every JSON field of Tasks 8, the checksum format, and how to read the data without this program.

- [ ] **Step 1: Failing tests**

```csharp
[Fact] Create_WritesLayout_AndCheckPasses     // capsule.json, FORMAT.md, checksums.sha256
[Fact] NonEmptyUnrelatedFolder_IsRefused_AndUntouched
[Fact] SecondOpen_IsRefused
[Fact] NewerFormat_IsRefusedForWriting
[Fact] Recovery_CrashBeforeManifest_RestoresOldData_AndRemovesNewOriginal
[Fact] Recovery_CrashAfterManifest_KeepsNewData
[Fact] Recovery_DoesNotRehashDamagedOriginal   // flip a byte, reopen, Check reports Damaged
[Fact] Check_ReportsDamaged_Missing_Unexpected
```

Crash tests set up the on-disk state by hand.

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: capsule format with checksums and crash recovery`.

### Task 8: Importer

**Files:** Create `src/Explorer/Capsule/{Importer.cs,DataWriter.cs}`; Test `tests/Explorer.Tests/ImporterTests.cs`

**Interfaces:**
- Consumes: Tasks 3–7.
- Produces:

```csharp
public sealed record ImportReport(int Chats, int Messages, IReadOnlyDictionary<int,int> MessagesPerYear,
    DateTimeOffset? First, DateTimeOffset? Last, int Attachments, int MissingAttachments, int RemoteReferences,
    int UnreadableFiles, int SkippedRecords, int SkippedEntries,
    IReadOnlyDictionary<string,int> UnknownFields, IReadOnlyDictionary<string,int> UnknownTypes,
    int HtmlImports, int UnreadImports, IReadOnlyList<ImportSummary> Imports);
public sealed record ImportSummary(string Id, string Kind, int Chats, int Messages, DateTimeOffset? First, DateTimeOffset? Last);
public sealed record ImportResult(bool AlreadyPresent, ImportReport Report);
public sealed class Importer(CapsuleStore store, Func<string,long>? freeBytes = null)
{
    public ImportResult Import(IReadOnlyList<string> paths);
    public ImportReport Rebuild();
}
```

`Import`:
1. Refuse if any input is inside the capsule or the capsule inside an input.
2. Open the inputs with `DownloadSet` (corrupt → `CapsuleException`, nothing written).
3. Drop inputs whose files are all already recorded (by SHA-256); none left → `AlreadyPresent`.
4. Require free space ≥ 2 × input bytes + 500 MB.
5. Copy into `.staging/`, verify hashes, rename to `originals/<NNNN>-<8 hex>/`. A folder input keeps its tree under that directory (symlinks skipped).
6. `Rebuild`.

`Rebuild`: read every import (regular + E2EE); resolve attachments in the own import first, then the others newest first; copy each found file to `media/<2 hex>/<sha256><lowercased extension>` via temp+rename; merge; write `.staging/data/`: `index.json` (`formatVersion`, `generation`, `owner`, `chats[{id,file,source,title,participants,messageCount,firstMs,lastMs}]`), `chats/<NNNNNN>.json` (camelCase of `MergedChat`, enums as strings), `report.json`; `Commit`; then delete media no longer referenced and refresh checksums. Extension kept only if 1–8 ASCII letters/digits.

An import with no chat files is still kept and counted in `UnreadImports` (or `HtmlImports`).

- [ ] **Step 1: Failing tests**

```csharp
[Fact] Import_KeepsOriginalByteForByte
[Fact] Import_WritesData_Media_Report_AndCheckPasses   // 👍 repaired in chats/000001.json
[Fact] ImportAgain_IsAlreadyPresent_AndChangesNothing  // same checksums file
[Fact] AttachmentInSecondRunsZip_Resolves              // MissingAttachments 1 -> 0
[Fact] MissingAttachment_IsCounted_RemoteUriNotMissing
[Fact] CorruptZip_LeavesCapsuleUnchanged
[Fact] FailureMidRebuild_LeavesCapsuleUnchanged        // freeBytes or an unreadable second input that throws
[Fact] NotEnoughSpace_IsRefusedBeforeCopying           // freeBytes: _ => 0
[Fact] InputInsideCapsule_IsRefused
[Fact] UnknownContent_IsKeptAndCountedUnread
[Fact] HtmlDownload_IsKeptAndCounted
[Fact] Rebuild_ReproducesSameChatFiles
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: import downloads into the capsule`.

### Task 9: Export a copy

**Files:** Create `src/Explorer/Capsule/Exporter.cs`; Test `tests/Explorer.Tests/ExporterTests.cs`

**Interfaces:** Produces `static CheckResult Exporter.Export(CapsuleStore store, string target, Func<string,long>? freeBytes = null)`.

Check the source first (not ok → `CapsuleException`, so damage is not copied over a good backup). Target must be missing or empty. Copy into `<target>.partial`, run `Checksums.Check` there, rename to `target` only if ok.

- [ ] **Step 1: Failing tests**

```csharp
[Fact] Export_CopyPassesCheck_AndCanBeOpened
[Fact] DamagedSource_IsRefused
[Fact] NonEmptyTarget_IsRefused_AndUntouched
[Fact] TargetInsideCapsule_IsRefused
[Fact] NotEnoughSpace_IsRefused
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: export a verified copy of the capsule`.

### Task 10: Shape report

**Files:** Create `src/Explorer/Import/ShapeReport.cs`; Test `tests/Explorer.Tests/ShapeReportTests.cs`

**Interfaces:** Produces `static string ShapeReport.Create(DownloadSet set)`.

Contents: counts of files per masked path pattern, and per pattern every JSON key path with value types and occurrence counts, plus a count of strings that look mis-encoded. Masking: a path segment or JSON key is printed only if it is on a fixed allow-list (known Meta folder names; the field names of Tasks 4 and 5 plus `participants,name,title,thread_path,is_still_participant,messages,magic_words,joinable_mode,image,thread_type,creation_timestamp,uri,profile_v2,full_name`); `message_<n>` and `.json/.html/<media extensions>` stay recognisable; everything else becomes `<x>`. An unknown key that is a plain identifier of ASCII lowercase and `_` is still masked: names can look like that.

- [ ] **Step 1: Failing tests**: plant `Zaphod` in a ZIP name, folder name, file name, JSON key, value, participant and URI.

```csharp
[Fact] PlantedNames_NeverAppear        // Assert.DoesNotContain("zaphod", report, OrdinalIgnoreCase)
[Fact] KnownKeys_TypesAndCounts_Appear // contains "messages[].sender_name: string ×2"
[Fact] UnknownKey_ShownAsMaskedWithType
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** PASS.
- [ ] **Step 5:** Commit `feat: shape report without values`.

### Task 11: Commands, fake downloads, docs

**Files:** Create `src/Explorer/Cli/Commands.cs`, `src/DemoArchive/MetaDownloadWriter.cs`, `README.md`, `docs/architecture.md`, `docs/format.md`; Modify `Program.cs`, `src/DemoArchive/Program.cs`; Test `tests/Explorer.Tests/{CliTests.cs,EndToEndTests.cs}`

**Interfaces:** Produces `static IReadOnlyList<string> MetaDownloadWriter.Write(string directory)` returning `[regular part 1 zip, regular part 2 zip, e2ee zip]`: invented people, umlauts and emoji written in the broken encoding, a split thread, one attachment crossing parts, one missing attachment, one E2EE chat with media.

Commands:

```
facebook-archive-explorer import <zip|folder>… --capsule <dir>
facebook-archive-explorer check <capsule>
facebook-archive-explorer export <capsule> <target>
facebook-archive-explorer reread <capsule>
facebook-archive-explorer shape <zip|folder>… --out <file>
```

`import` prints the report as counts, states that encrypted-chat support and the format as a whole are unverified, and that the capsule is unencrypted. `check` prints counts and capsule paths, with everything below `originals/<id>/` shown as `originals/<id>/<file>`. `shape` refuses to overwrite and refuses `--out` inside an input. Unexpected exceptions print the exception type only.

README: what it is, current state (command line only), how to request both downloads (menu names unverified), the commands, privacy, unencrypted warning.

- [ ] **Step 1: Failing tests**

```csharp
[Fact] EndToEnd_Import_Check_Export_OverFakeDownload
       // exit 0 each; output contains "1 missing"; contains none of the fake people's names
[Fact] Errors_DoNotLeakInputNames        // corrupt "Zaphod.zip": stderr lacks "Zaphod", exit 1
[Theory] ("import") ("check") ("export","x") ("shape")  MissingArguments_AreUsageErrors  // 2
```

- [ ] **Step 2:** FAIL. **Step 3:** implement. **Step 4:** `dotnet test` → all PASS; `dotnet publish src/Explorer -c Release -r osx-arm64 -o artifacts/osx-arm64` then run `import` on the fake download with the binary → exit 0.
- [ ] **Step 5:** Commit `feat: command line for capsule and import`.
