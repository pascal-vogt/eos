namespace eos.core.vertec.cache.presence
{
  using System;
  using System.Collections.Generic;
  using System.Linq;
  using System.Text.RegularExpressions;
  using System.Threading.Tasks;
  using configuration;
  using requests;

  public class PresenceCacheManager : VertecCacheManager<PresenceCacheKey, List<Presence>>
  {
    private static readonly Regex FileNameRegex = new("presence-([0-9]{4})-([0-9]{2}).json");
    private readonly VertecRequestsManager _vertecRequestsManager;

    public PresenceCacheManager(Configuration configuration, VertecRequestsManager vertecRequestsManager)
      : base(configuration, "presence")
    {
      this._vertecRequestsManager = vertecRequestsManager;
    }

    public override string GetFileName(PresenceCacheKey cacheKey)
    {
      return $"presence-{cacheKey.Year:D4}-{cacheKey.Month:D2}.json";
    }

    public override PresenceCacheKey GetCacheKey(string fileName)
    {
      var match = FileNameRegex.Match(fileName);
      if (!match.Success)
      {
        return null;
      }

      return new PresenceCacheKey { Year = int.Parse(match.Groups[1].Value), Month = int.Parse(match.Groups[2].Value) };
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

    public override async Task<List<Presence>> LoadDataRemotely(PresenceCacheKey cacheKey)
    {
      var nextMonth = new DateTime(cacheKey.Year, cacheKey.Month, 1).AddMonths(1);
      string timeRestriction =
        $"(von >= encodeDate({cacheKey.Year},{cacheKey.Month},1)) and (von < encodeDate({nextMonth.Year},{nextMonth.Month},1))";

      long userId = await this._vertecRequestsManager.GetCurrentUserId();
      var results = await this._vertecRequestsManager.Query(
        $"/objects/projektbearbeiter/{userId}",
        $"praesenzzeiten->select({timeRestriction})",
        new[] { "von", "bis", "text" }
      );

      var entries = new List<Presence>();
      foreach (var result in results)
      {
        var entry = new Presence();
        entries.Add(entry);

        if (result.Values.TryGetValue("von", out var von) && !string.IsNullOrWhiteSpace(von))
        {
          if (von.EndsWith('Z'))
          {
            von = von[..^1];
          }
          entry.From = von;
        }
        if (result.Values.TryGetValue("bis", out var bis) && !string.IsNullOrWhiteSpace(bis))
        {
          if (bis.EndsWith('Z'))
          {
            bis = bis[..^1];
          }
          entry.To = bis;
        }
        if (result.Values.TryGetValue("text", out var text))
        {
          entry.Text = text;
        }
      }

      return entries.OrderBy(o => o.From).ToList();
    }
  }
}
