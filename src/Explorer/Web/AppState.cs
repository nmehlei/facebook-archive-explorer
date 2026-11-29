using System.Text.Json;
using FacebookArchive.Capsule;
using FacebookArchive.Index;
using Microsoft.Data.Sqlite;

namespace FacebookArchive.Web;

public sealed record Job(string Kind, string State, string? Error = null, bool AlreadyPresent = false);

public sealed record CapsuleView(
    string Path,
    bool Available,
    int Imports,
    ImportReport? Report,
    IReadOnlyList<GuideStep> Steps,
    DateTimeOffset? CopiedUtc,
    string? CopiedTo,
    int Generation = 0,
    IReadOnlyList<string>? Kits = null);

/// <summary>
/// The chosen capsule and the one operation that may be changing it. The capsule is opened (and locked) only for
/// the duration of an operation.
/// </summary>
public sealed class AppState(AppPaths paths, string? capsule, Func<string, long>? freeBytes)
{
    private readonly object _gate = new();
    private string? _capsule = capsule is null ? Settings.ReadCapsule(paths) : System.IO.Path.GetFullPath(capsule);
    private Job _job = new("none", "idle");
    private int _readers;

    public Job Job
    {
        get
        {
            lock (_gate)
            {
                return _job;
            }
        }
    }

    /// <summary>Finishes whatever a crash left behind, so the first page shows the true state.</summary>
    public void Recover()
    {
        if (_capsule is null || !File.Exists(System.IO.Path.Combine(_capsule, "capsule.json")))
        {
            return;
        }
        try
        {
            using var store = CapsuleStore.Open(_capsule);
        }
        catch (Exception)
        {
            // in use, newer, not writable, damaged: the page must still start, and the next operation says why
        }
    }

    public CapsuleView? View()
    {
        var root = _capsule;
        if (root is null)
        {
            return null;
        }
        try
        {
            var manifest = JsonSerializer.Deserialize<Manifest>(
                File.ReadAllText(System.IO.Path.Combine(root, "capsule.json")), CapsuleStore.Json)!;
            var report = Importer.ReadReport(root);
            var guide = GuideStore.Read(root);
            return new(root, true, manifest.Imports.Count, report, GuideStore.Evaluate(manifest, report, guide), guide.CopiedUtc, guide.CopiedTo, manifest.Generation, Kit.In(root));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new(root, false, 0, null, [], null, null);
        }
    }

    public void Choose(string path)
    {
        Exclusive(() =>
        {
            using var store = CapsuleStore.OpenOrCreate(path);
            _capsule = store.Root;
            Settings.RememberCapsule(paths, store.Root);
        });
    }

    public void Tick(string step, bool done) => Exclusive(() =>
    {
        using var store = CapsuleStore.Open(Chosen());
        GuideStore.SetDone(store, step, done);
    });

    public void StartImport(IReadOnlyList<string> inputs) => Start("import", root =>
    {
        using var store = CapsuleStore.Open(root);
        return new Importer(store, freeBytes).Import(inputs).AlreadyPresent;
    });

    public void StartExport(string target) => Start("export", root =>
    {
        using var store = CapsuleStore.Open(root);
        if (!Exporter.Export(store, target, freeBytes).Ok)
        {
            throw new CapsuleException("the copy did not match the capsule and was removed");
        }
        GuideStore.RecordCopy(store, System.IO.Path.GetFullPath(target), DateTimeOffset.UtcNow);
        return false;
    });

    public void StartKit(string kit) => Start("kit", root =>
    {
        using var store = CapsuleStore.Open(root);
        return !Kit.Add(store, kit, freeBytes);
    });

    public void StartCheck() => Start("check", root =>
    {
        var result = Checksums.Check(root);
        return result.Ok
            ? false
            : throw new CapsuleException(
                $"damaged: {result.Damaged.Count}, missing: {result.Missing.Count}, unexpected: {result.Unexpected.Count} — run 'check' in a terminal for details");
    });

    private static readonly object IndexGate = new();

    /// <summary>
    /// Answers a question from the index of the chosen capsule. Never while a job changes the capsule; the index is
    /// built first if the capsule has changed since it was made.
    /// </summary>
    public T Read<T>(Func<Queries, T> question)
    {
        string root;
        lock (_gate)
        {
            if (_job.State == "running")
            {
                throw new BusyException();
            }
            root = Chosen();
            _readers++; // a job that starts now waits for this read to finish
        }
        try
        {
            var snapshot = CapsuleReader.Snapshot(root);
            string database;
            lock (IndexGate)
            {
                database = IndexBuilder.EnsureCurrent(snapshot, paths.CacheDirectory);
            }
            using var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
            connection.Open();
            return question(new Queries(connection, snapshot.Owner ?? Settings.ReadMe(paths, snapshot.CapsuleId)));
        }
        finally
        {
            lock (_gate)
            {
                _readers--;
                Monitor.PulseAll(_gate);
            }
        }
    }

    /// <summary>Who "me" is, with the owner and owner's picture as the capsule has them.</summary>
    public (string? Name, string? Picture, string? Owner) Me()
    {
        var snapshot = Snapshot();
        return (snapshot.Owner ?? Settings.ReadMe(paths, snapshot.CapsuleId), snapshot.OwnerPicture, snapshot.Owner);
    }

    public void SetMe(string name) => Settings.RememberMe(paths, Snapshot().CapsuleId, name);

    /// <summary>The media folder of the chosen capsule (read-only use).</summary>
    public MediaFiles Media() => new(Snapshot().Root);

    private CapsuleSnapshot Snapshot()
    {
        string root;
        lock (_gate)
        {
            if (_job.State == "running")
            {
                throw new BusyException();
            }
            root = Chosen();
        }
        return CapsuleReader.Snapshot(root);
    }

    private string Chosen() => _capsule ?? throw new CapsuleException("choose a capsule folder first");

    private void Exclusive(Action action)
    {
        lock (_gate)
        {
            if (_job.State == "running")
            {
                throw new BusyException();
            }
            action();
        }
    }

    private void Start(string kind, Func<string, bool> work)
    {
        string root;
        lock (_gate)
        {
            if (_job.State == "running")
            {
                throw new BusyException();
            }
            root = Chosen();
            _job = new(kind, "running");
        }
        _ = Task.Run(() =>
        {
            lock (_gate)
            {
                while (_readers > 0)
                {
                    Monitor.Wait(_gate); // reads that are already running see the capsule as it was
                }
            }
            Job finished;
            try
            {
                finished = new(kind, "done", AlreadyPresent: work(root));
            }
            catch (Exception e)
            {
                finished = new(kind, "failed", Describe(e));
            }
            lock (_gate)
            {
                _job = finished;
            }
        });
    }

    /// <summary>Our own messages, otherwise the exception type only: other messages can contain names.</summary>
    internal static string Describe(Exception e) => e is CapsuleException ? e.Message : e.GetType().Name;
}

public sealed class BusyException : Exception;
