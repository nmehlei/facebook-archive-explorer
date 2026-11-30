using System.Security.Cryptography;
using System.Text;

namespace FacebookArchive.Import;

public sealed record MergedChat(
    string Id,
    SourceKind Source,
    string Title,
    IReadOnlyList<string> Participants,
    IReadOnlyList<string> Folders,
    IReadOnlyList<Message> Messages);

/// <summary>
/// Combines the chats of several downloads. Nothing is ever removed: a message is dropped only as a copy of an
/// identical one (sender, time, text, kinds of attachments). When in doubt, chats stay separate.
/// </summary>
public static class Merger
{
    /// <param name="imports">Oldest first. Attachments are already resolved.</param>
    public static IReadOnlyList<MergedChat> Merge(IReadOnlyList<IReadOnlyList<Chat>> imports)
    {
        var all = imports.SelectMany(chats => chats).ToList();

        var regular = all
            .Where(c => c.Source == SourceKind.Regular)
            .GroupBy(c => c.Key!, StringComparer.Ordinal)
            .Select(g => Combine($"r:{g.Key}", [.. g]));

        var encrypted = GroupEncrypted(all.Where(c => c.Source == SourceKind.E2ee))
            .Select(group => Combine("", group))
            .Select(chat => chat with { Id = EncryptedId(chat) });

        return [.. regular.Concat(encrypted).OrderBy(c => c.Id, StringComparer.Ordinal)];
    }

    /// <summary>No id links these chats: same participants AND at least one identical message, transitively.</summary>
    private static IEnumerable<List<Chat>> GroupEncrypted(IEnumerable<Chat> chats)
    {
        var groups = new List<(string People, HashSet<string> Messages, List<(int Order, Chat Chat)> Chats)>();
        var order = 0;
        foreach (var chat in chats)
        {
            var people = People(chat.Participants);
            var messages = chat.Messages.Select(Identity).ToHashSet(StringComparer.Ordinal);
            var members = new List<(int, Chat)> { (order++, chat) };
            for (var i = groups.Count - 1; i >= 0; i--)
            {
                if (groups[i].People == people && groups[i].Messages.Overlaps(messages))
                {
                    messages.UnionWith(groups[i].Messages);
                    members.AddRange(groups[i].Chats);
                    groups.RemoveAt(i);
                }
            }
            groups.Add((people, messages, members));
        }
        return groups.Select(g => g.Chats.OrderBy(c => c.Order).Select(c => c.Chat).ToList());
    }

    private static MergedChat Combine(string id, List<Chat> oldestFirst)
    {
        // every identity keeps as many copies as the input with the most of them
        var slots = new Dictionary<string, List<Message>>(StringComparer.Ordinal);
        var order = new List<List<Message>>();
        foreach (var chat in oldestFirst)
        {
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var message in chat.Messages)
            {
                var identity = Identity(message);
                if (!slots.TryGetValue(identity, out var copies))
                {
                    slots[identity] = copies = [];
                }
                var index = seen.GetValueOrDefault(identity);
                seen[identity] = index + 1;
                if (index < copies.Count)
                {
                    copies[index] = Join(copies[index], message);
                }
                else
                {
                    copies.Add(message);
                    order.Add(copies);
                }
            }
        }

        var next = new Dictionary<List<Message>, int>(ReferenceEqualityComparer.Instance);
        var messages = order.Select(copies =>
        {
            var index = next.GetValueOrDefault(copies);
            next[copies] = index + 1;
            return copies[index];
        });

        var newest = oldestFirst[^1];
        return new MergedChat(
            id,
            newest.Source,
            newest.Title,
            [.. oldestFirst.SelectMany(c => c.Participants).Distinct(StringComparer.Ordinal)],
            [.. oldestFirst.Select(c => c.Folder).Distinct(StringComparer.Ordinal)],
            [.. messages.OrderBy(m => m.TimestampMs)]);
    }

    private static Message Join(Message older, Message newer)
    {
        var extra = new Dictionary<string, System.Text.Json.JsonElement>(older.Extra, StringComparer.Ordinal);
        foreach (var (key, value) in newer.Extra)
        {
            extra[key] = value;
        }
        return newer with
        {
            Type = newer.Type ?? older.Type,
            Unsent = older.Unsent || newer.Unsent,
            CallSeconds = newer.CallSeconds ?? older.CallSeconds,
            Share = newer.Share ?? older.Share,
            Reactions = [.. older.Reactions.Union(newer.Reactions)],
            // identical identity means equally many attachments of the same kinds
            Attachments = [.. older.Attachments.Zip(newer.Attachments, Better)],
            Extra = extra,
        };
    }

    private static Attachment Better(Attachment older, Attachment newer) =>
        older.MediaPath is not null && (newer.MediaPath is null || older.Bytes > newer.Bytes) ? older : newer;

    private static string Identity(Message m) =>
        string.Join('\u0001', m.Sender, m.TimestampMs, m.Text ?? "", string.Join(',', m.Attachments.Select(a => a.Kind)));

    private static string People(IEnumerable<string> participants) =>
        string.Join('\u0001', participants.Order(StringComparer.Ordinal));

    private static string EncryptedId(MergedChat chat)
    {
        var first = chat.Messages.Count > 0 ? Identity(chat.Messages[0]) : chat.Title;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{People(chat.Participants)}\u0002{first}"));
        return $"e:{Convert.ToHexStringLower(hash)[..16]}";
    }
}
