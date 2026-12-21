namespace SurfaceFrame;

internal sealed class PhotoRotation
{
    private IReadOnlyList<PhotoItem> collection = [];
    private Queue<string> remaining = new();
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);
    private Dictionary<string, PhotoItem> byKey = new(StringComparer.Ordinal);
    private readonly List<string> recent = [];
    private readonly string? history;
    private static string Fingerprint(string key) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));

    internal PhotoRotation(string? historyPath = null)
    {
        history = historyPath;
        if (history == null || !File.Exists(history)) return;
        try { recent.AddRange(File.ReadLines(history).Take(128).Where(x => x.Length == 64)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal void RecordShown(string key)
    {
        string id = Fingerprint(key);
        recent.Remove(id);
        recent.Insert(0, id);
        if (recent.Count > 128) recent.RemoveAt(128);
        if (history == null) return;
        try
        {
            File.WriteAllLines(history + ".tmp", recent);
            File.Move(history + ".tmp", history, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private string? last;
    private bool shuffle;
    internal Func<PhotoItem,bool>? Priority { get; set; }
    private DateTime priorityDay;
    private bool hadPriority;
    internal void PreferPartner(Func<PhotoItem,int> score)
    {
        if (remaining.Count < 2) return;
        var best = remaining.Take(512).MinBy(k => score(byKey[k]));
        if (best == null || score(byKey[best]) >= 100 || best == remaining.Peek()) return;
        remaining = new Queue<string>(remaining.Where(k => k != best).Prepend(best));
    }

    internal void Update(IReadOnlyList<PhotoItem> items, bool randomOrder)
    {
        collection = items.DistinctBy(item => item.Key).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.Ordinal).ToArray();
        byKey = collection.ToDictionary(item => item.Key, StringComparer.Ordinal);
        seen.RemoveWhere(key => !byKey.ContainsKey(key));
        var pending = collection.Select(item => item.Key).Where(key => !seen.Contains(key)).ToArray();
        var queued = remaining.Where(byKey.ContainsKey).ToHashSet(StringComparer.Ordinal);
        bool changed = shuffle != randomOrder || queued.Count != remaining.Count || !queued.SetEquals(pending);
        var today = DateTime.Today;
        changed |= hadPriority != (Priority != null) || Priority != null && priorityDay != today;
        priorityDay = today;
        hadPriority = Priority != null;
        shuffle = randomOrder;
        if (changed)
            SetQueue(pending, avoidImmediateRepeat: false);
    }

    internal PhotoItem? Next()
    {
        if (collection.Count == 0)
            return null;
        if (remaining.Count == 0)
        {
            seen.Clear();
            SetQueue(collection.Select(item => item.Key).ToArray(), avoidImmediateRepeat: true);
        }
        // Defer recently displayed photos without removing them from this cycle.
        if (shuffle && recent.Count > 0 && remaining.Count > 1)
        {
            int window = Math.Min(recent.Count, Math.Max(1, collection.Count / 3));
            int attempts = Math.Min(window, remaining.Count - 1);
            while (attempts-- > 0 && recent.IndexOf(Fingerprint(remaining.Peek()), 0, window) >= 0)
                remaining.Enqueue(remaining.Dequeue());
        }
        string key = remaining.Dequeue();
        seen.Add(key);
        last = key;
        return byKey[key];
    }

    private void SetQueue(string[] cycle, bool avoidImmediateRepeat)
    {
        if (shuffle)
        {
            Random.Shared.Shuffle(cycle.AsSpan());
            if (avoidImmediateRepeat && cycle.Length > 1 && cycle[0] == last)
                (cycle[0], cycle[1]) = (cycle[1], cycle[0]);
        }
        if (Priority != null) cycle = cycle.OrderByDescending(k => Priority(byKey[k])).ToArray();
        remaining = new Queue<string>(cycle);
    }
}
