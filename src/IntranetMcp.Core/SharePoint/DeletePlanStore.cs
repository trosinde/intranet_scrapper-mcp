namespace IntranetMcp.Core.SharePoint;

/// <summary>
/// Plans of dry-run deletes (sharepoint-write spec: delete in two steps). A plan is bound to the client and the
/// folder, valid for <see cref="Lifetime"/> and used once.
/// </summary>
public sealed class DeletePlanStore(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, DeletePlan> _plans = new(StringComparer.Ordinal);

    public string Add(string client, string folderPath, IReadOnlyList<SharePointItem> items)
    {
        var id = Guid.NewGuid().ToString("N");
        lock (_gate)
        {
            Purge();
            _plans[id] = new DeletePlan(client, folderPath, items, time.GetUtcNow() + Lifetime);
        }

        return id;
    }

    /// <summary>Removes and returns the plan if it exists, is not expired and belongs to client and folder.</summary>
    public DeletePlan? Take(string? planId, string client, string folderPath)
    {
        lock (_gate)
        {
            Purge();
            if (planId is null || !_plans.Remove(planId, out var plan))
            {
                return null;
            }

            return plan.Client == client && string.Equals(plan.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase) ? plan : null;
        }
    }

    private void Purge()
    {
        var now = time.GetUtcNow();
        foreach (var expired in _plans.Where(p => p.Value.Expires <= now).Select(p => p.Key).ToList())
        {
            _plans.Remove(expired);
        }
    }
}

public sealed record DeletePlan(string Client, string FolderPath, IReadOnlyList<SharePointItem> Items, DateTimeOffset Expires)
{
    /// <summary>Files that are still the same in <paramref name="current"/> (id, size, modified time) and the others as skipped.</summary>
    public (IReadOnlyList<SharePointItem> Same, IReadOnlyList<SharePointItem> Changed) Compare(IReadOnlyList<SharePointItem> current)
    {
        var planned = Items.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
        var same = new List<SharePointItem>();
        var changed = new List<SharePointItem>();
        foreach (var item in current.Where(i => !i.IsFolder))
        {
            if (planned.TryGetValue(item.Id, out var p) && p.Size == item.Size && p.Modified == item.Modified)
            {
                same.Add(item);
            }
            else
            {
                changed.Add(item);
            }
        }

        return (same, changed);
    }
}
