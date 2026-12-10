using System.Text.Json;
using IntranetMcp.Core.Configuration;

namespace IntranetMcp.Core.Sites;

/// <summary>Result of importing rules from a JSON file.</summary>
public sealed record ImportResult(int Added, int Updated, IReadOnlyList<string> Errors);

/// <summary>
/// The site rules in sites.json (site-access spec: rules apply at once). Thread-safe; every change is saved
/// atomically and raises <see cref="Changed"/>, so the next decision of every client uses it.
/// </summary>
public sealed class SiteRuleStore
{
    public const int CurrentSchemaVersion = 1;

    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private SiteRuleSet _current = SiteRuleSet.Empty;
    private Dictionary<string, DateTimeOffset> _dismissed = new(StringComparer.OrdinalIgnoreCase);

    public SiteRuleStore(string path, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(time);
        _path = path;
        _time = time;
    }

    public event EventHandler? Changed;

    public string Path => _path;

    /// <summary>Set when sites.json could not be read at start-up and was kept as a backup.</summary>
    public string? BrokenBackup { get; private set; }

    /// <summary>Rules in sites.json that are no longer valid; they were skipped (and are kept in the file until the next save).</summary>
    public IReadOnlyList<string> SkippedOnLoad { get; private set; } = [];

    public SiteRuleSet Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Hosts the user dismissed from "New sites", with the time of dismissal.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> Dismissed
    {
        get
        {
            lock (_gate)
            {
                return new Dictionary<string, DateTimeOffset>(_dismissed, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    public SiteRuleSet Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                _current = SiteRuleSet.Empty;
                _dismissed.Clear();
                return _current;
            }

            try
            {
                var file = JsonSerializer.Deserialize<SitesFileDto>(File.ReadAllText(_path), JsonFiles.Options)
                    ?? throw new JsonException("sites.json is empty.");
                var skipped = new List<string>();
                var rules = ToRules(file.Rules, RuleSource.User, keepSource: true, skipped);
                _current = new SiteRuleSet(rules, file.DefaultMode == AccessMode.Blocked ? AccessMode.Blocked : AccessMode.Ask);
                _dismissed = new Dictionary<string, DateTimeOffset>(file.DismissedSites ?? [], StringComparer.OrdinalIgnoreCase);
                SkippedOnLoad = skipped;
            }
            catch (JsonException)
            {
                BrokenBackup = JsonFiles.KeepBroken(_path, _time);
                _current = SiteRuleSet.Empty;
                _dismissed.Clear();
            }

            return _current;
        }
    }

    /// <summary>Adds the rule or replaces the rule with the same pattern (its creation time is kept).</summary>
    public SiteRule Upsert(SiteRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (SiteRule.ValidateSearchUrl(rule.SearchUrl) is { } error)
        {
            throw new ArgumentException(error, nameof(rule));
        }

        SiteRule saved;
        lock (_gate)
        {
            var existing = _current.Find(rule.Pattern);
            saved = rule with
            {
                SearchUrl = string.IsNullOrWhiteSpace(rule.SearchUrl) ? null : rule.SearchUrl.Trim(),
                ContentSelector = string.IsNullOrWhiteSpace(rule.ContentSelector) ? null : rule.ContentSelector.Trim(),
                Label = string.IsNullOrWhiteSpace(rule.Label) ? null : rule.Label.Trim(),
                Created = existing?.Created ?? rule.Created ?? _time.GetUtcNow(),
            };
            Save(new SiteRuleSet([.. _current.Rules.Where(r => !r.Pattern.Equals(rule.Pattern)), saved], _current.DefaultMode));
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    /// <summary>Sets the mode of a pattern; an existing rule keeps its label, search URL and selector.</summary>
    public SiteRule SetMode(SitePattern pattern, AccessMode mode, RuleSource source)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var existing = Current.Find(pattern);
        return Upsert(existing is null
            ? new SiteRule(pattern, mode, Source: source)
            : existing with { Mode = mode, Source = source });
    }

    public bool Remove(SitePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        lock (_gate)
        {
            if (_current.Find(pattern) is null)
            {
                return false;
            }

            Save(new SiteRuleSet(_current.Rules.Where(r => !r.Pattern.Equals(pattern)), _current.DefaultMode));
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Ask or Blocked; Allowed is not offered as default (site-access spec).</summary>
    public void SetDefaultMode(AccessMode mode)
    {
        lock (_gate)
        {
            Save(new SiteRuleSet(_current.Rules, mode));
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Hides a host from "New sites" until it is called again.</summary>
    public void Dismiss(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        lock (_gate)
        {
            _dismissed[host] = _time.GetUtcNow();
            Save(_current);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The rules and the default as JSON in the format of sites.json (without dismissed sites).</summary>
    public string Export()
    {
        var current = Current;
        return JsonSerializer.Serialize(new SitesFileDto
        {
            DefaultMode = current.DefaultMode,
            Rules = [.. current.Rules.OrderBy(r => r.Pattern.ToString(), StringComparer.OrdinalIgnoreCase).Select(ToDto)],
            DismissedSites = null,
        }, JsonFiles.Options);
    }

    /// <summary>
    /// Imports rules from <paramref name="json"/> (format of <see cref="Export"/>). With <paramref name="replace"/>
    /// the current rules are dropped first. Invalid rules are reported and skipped; the default is not changed.
    /// </summary>
    public ImportResult Import(string json, bool replace)
    {
        ArgumentNullException.ThrowIfNull(json);
        SitesFileDto file;
        try
        {
            file = JsonSerializer.Deserialize<SitesFileDto>(json, JsonFiles.Options) ?? throw new JsonException("empty");
        }
        catch (JsonException ex)
        {
            throw new FormatException("The file is not a site rule export.", ex);
        }

        var errors = new List<string>();
        var incoming = ToRules(file.Rules, RuleSource.Import, keepSource: false, errors);
        int added = 0, updated = 0;
        lock (_gate)
        {
            var rules = replace ? [] : _current.Rules.ToList();
            foreach (var rule in incoming)
            {
                var index = rules.FindIndex(r => r.Pattern.Equals(rule.Pattern));
                var stamped = rule with { Created = rule.Created ?? _time.GetUtcNow() };
                if (index >= 0)
                {
                    rules[index] = stamped;
                    updated++;
                }
                else
                {
                    rules.Add(stamped);
                    added++;
                }
            }

            Save(new SiteRuleSet(rules, _current.DefaultMode));
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return new ImportResult(added, updated, errors);
    }

    private void Save(SiteRuleSet next)
    {
        var dto = new SitesFileDto
        {
            DefaultMode = next.DefaultMode,
            Rules = [.. next.Rules.Select(ToDto)],
            DismissedSites = _dismissed.Count == 0 ? null : new Dictionary<string, DateTimeOffset>(_dismissed, StringComparer.OrdinalIgnoreCase),
        };
        JsonFiles.WriteAtomic(_path, JsonSerializer.Serialize(dto, JsonFiles.Options));
        _current = next;
        SkippedOnLoad = [];
    }

    private static List<SiteRule> ToRules(IEnumerable<RuleDto>? rules, RuleSource fallback, bool keepSource, List<string> errors)
    {
        var result = new List<SiteRule>();
        foreach (var dto in rules ?? [])
        {
            if (!SitePattern.TryParse(dto.Pattern, out var pattern, out var error))
            {
                errors.Add($"{dto.Pattern}: {error}");
                continue;
            }

            if (SiteRule.ValidateSearchUrl(dto.SearchUrl) is { } searchError)
            {
                errors.Add($"{dto.Pattern}: {searchError}");
                continue;
            }

            if (result.Any(r => r.Pattern.Equals(pattern)))
            {
                errors.Add($"{dto.Pattern}: listed twice, the first entry is used.");
                continue;
            }

            result.Add(new SiteRule(pattern, dto.Mode, dto.Label, dto.SearchUrl, dto.ContentSelector,
                keepSource ? dto.Source ?? fallback : fallback, dto.Created));
        }

        return result;
    }

    private static RuleDto ToDto(SiteRule rule) => new()
    {
        Pattern = rule.Pattern.ToString(),
        Mode = rule.Mode,
        Label = rule.Label,
        SearchUrl = rule.SearchUrl,
        ContentSelector = rule.ContentSelector,
        Source = rule.Source,
        Created = rule.Created,
    };

    private sealed class SitesFileDto
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        public AccessMode DefaultMode { get; set; } = AccessMode.Ask;

        public List<RuleDto>? Rules { get; set; } = [];

        public Dictionary<string, DateTimeOffset>? DismissedSites { get; set; }
    }

    private sealed class RuleDto
    {
        public string Pattern { get; set; } = string.Empty;

        public AccessMode Mode { get; set; } = AccessMode.Ask;

        public string? Label { get; set; }

        public string? SearchUrl { get; set; }

        public string? ContentSelector { get; set; }

        public RuleSource? Source { get; set; }

        public DateTimeOffset? Created { get; set; }
    }
}
