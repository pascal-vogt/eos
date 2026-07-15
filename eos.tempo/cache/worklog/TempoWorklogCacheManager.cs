namespace eos.core.tempo.cache.worklog
{
  using System;
  using System.Collections.Generic;
  using System.Linq;
  using System.Text.RegularExpressions;
  using System.Threading.Tasks;
  using configuration;
  using requests;

  public class TempoWorklogCacheManager : TempoCacheManager<TempoWorklogCacheKey, List<TempoWorklogEntry>>
  {
    private static readonly Regex FileNameRegex = new Regex("tempo-worklogs-([0-9]{4})-([0-9]{2}).json");
    private readonly TempoRequestsManager _tempoRequestsManager;
    private readonly TempoIssueKeyResolver _issueKeyResolver;

    public TempoWorklogCacheManager(Configuration configuration, TempoRequestsManager tempoRequestsManager, TempoIssueKeyResolver issueKeyResolver)
      : base(configuration, "work logs")
    {
      this._tempoRequestsManager = tempoRequestsManager;
      this._issueKeyResolver = issueKeyResolver;
    }

    public override string GetFileName(TempoWorklogCacheKey cacheKey)
    {
      return $"tempo-worklogs-{cacheKey.Year:D4}-{cacheKey.Month:D2}.json";
    }

    public override TempoWorklogCacheKey GetCacheKey(string fileName)
    {
      var match = FileNameRegex.Match(fileName);
      if (!match.Success)
      {
        return null;
      }

      return new TempoWorklogCacheKey { Year = int.Parse(match.Groups[1].Value), Month = int.Parse(match.Groups[2].Value) };
    }

    public Tuple<DateTime, DateTime> GetMinMaxRange()
    {
      DateTime? min = null;
      DateTime? max = null;
      this.GetAllCacheKeys()
        .ForEach(key =>
        {
          if (!min.HasValue || min.Value > key.RangeStart)
          {
            min = key.RangeStart;
          }
          if (!max.HasValue || max.Value < key.RangeEnd)
          {
            max = key.RangeEnd;
          }
        });

      if (!max.HasValue || !min.HasValue)
      {
        throw new Exception("no min-max range found");
      }
      return new Tuple<DateTime, DateTime>(min.Value, max.Value);
    }

    public override async Task<List<TempoWorklogEntry>> LoadDataRemotely(TempoWorklogCacheKey cacheKey)
    {
      var entries = await this._tempoRequestsManager.GetWorklogs(cacheKey.RangeStart, cacheKey.RangeEnd);
      await this._issueKeyResolver.ResolveAsync(entries);

      // collapse entries that share the same day and description: sum the hours, keep the earliest CreaDate
      // (CreaDate is an ISO-8601 UTC timestamp, so the lexicographic minimum is the chronological one)
      return entries
        .GroupBy(e => new { e.Date, e.Description })
        .Select(g => new TempoWorklogEntry
        {
          Date = g.Key.Date,
          Description = g.Key.Description,
          Hours = g.Sum(e => e.Hours),
          CreaDate = g.Min(e => e.CreaDate),
          // keep the individual worklog spans as a backup; ordinal sort of "HH:mm..." is chronological.
          // duplicates are kept on purpose: two identical worklogs are two entries to restore.
          TimeSpans = g.SelectMany(e => e.TimeSpans).OrderBy(s => s, StringComparer.Ordinal).ToList(),
        })
        .OrderBy(o => o.Date)
        .ThenBy(o => o.CreaDate)
        .ToList();
    }
  }
}
