namespace eos.core.vertec.cache.worklog
{
  using System;
  using System.Collections.Generic;
  using System.Linq;
  using System.Text.RegularExpressions;
  using System.Threading.Tasks;
  using configuration;
  using requests;

  public class WorkLogCacheManager : VertecCacheManager<WorkLogCacheKey, List<WorkLogEntry>>
  {
    private static readonly Regex FileNameRegex = new Regex("work-logs-([0-9]{4})-([0-9]{2}).json");
    private readonly VertecRequestsManager _vertecRequestsManager;

    public WorkLogCacheManager(Configuration configuration, VertecRequestsManager vertecRequestsManager)
      : base(configuration, "work logs")
    {
      this._vertecRequestsManager = vertecRequestsManager;
    }

    public override string GetFileName(WorkLogCacheKey cacheKey)
    {
      return $"work-logs-{cacheKey.Year:D4}-{cacheKey.Month:D2}.json";
    }

    public override WorkLogCacheKey GetCacheKey(string fileName)
    {
      var match = FileNameRegex.Match(fileName);
      if (!match.Success)
      {
        return null;
      }

      return new WorkLogCacheKey { Year = int.Parse(match.Groups[1].Value), Month = int.Parse(match.Groups[2].Value) };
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

    public override async Task<List<WorkLogEntry>> LoadDataRemotely(WorkLogCacheKey cacheKey)
    {
      var rangeStart = cacheKey.RangeStart;
      var rangeEnd = cacheKey.RangeEnd;

      var entries = new List<WorkLogEntry>();
      entries.AddRange(await this.GetEntriesInternal("offeneLeistungen", rangeStart, rangeEnd));
      entries.AddRange(await this.GetEntriesInternal("verrechneteLeistungen", rangeStart, rangeEnd));
      return entries.OrderBy(o => o.Date).ThenBy(o => o.CreaDate).ToList();
      ;
    }

    private async Task<List<WorkLogEntry>> GetEntriesInternal(string collectionName, DateTime rangeStart, DateTime rangeEnd)
    {
      string timeRestriction =
        $"(datum >= encodeDate({rangeStart.Year},{rangeStart.Month},{rangeStart.Day})) and (datum <= encodeDate({rangeEnd.Year},{rangeEnd.Month},{rangeEnd.Day}))";

      long userId = await this._vertecRequestsManager.GetCurrentUserId();
      var results = await this._vertecRequestsManager.Query(
        $"/objects/projektbearbeiter/{userId}",
        $"{collectionName}->select({timeRestriction})",
        new[] { "datum", "text", "minutenInt", "creationDateTime" },
        new[] { new KeyValuePair<string, string>("projekt", "projekt.code"), new KeyValuePair<string, string>("phase", "phase.code") }
      );

      var entries = new List<WorkLogEntry>();
      foreach (var result in results)
      {
        var entry = new WorkLogEntry();
        entries.Add(entry);

        if (result.Values.TryGetValue("datum", out var datum))
        {
          entry.Date = datum; // yyyy-MM-dd format
        }
        if (result.Values.TryGetValue("minutenInt", out var minutenInt) && !string.IsNullOrEmpty(minutenInt))
        {
          entry.Hours = int.Parse(minutenInt) / 60m;
        }
        if (result.Values.TryGetValue("text", out var text))
        {
          entry.Description = text;
        }
        if (result.Values.TryGetValue("projekt", out var projekt))
        {
          entry.Project = projekt;
        }
        if (result.Values.TryGetValue("phase", out var phase))
        {
          entry.Phase = phase;
        }
        if (result.Values.TryGetValue("creationDateTime", out var creationDateTime) && !string.IsNullOrEmpty(creationDateTime))
        {
          if (creationDateTime.EndsWith('Z'))
          {
            creationDateTime = creationDateTime[..^1];
          }
          entry.CreaDate = creationDateTime;
        }
      }

      return entries;
    }
  }
}
