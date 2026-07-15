using System.Globalization;
using System.Text.RegularExpressions;
using eos.core.configuration;
using eos.core.tempo.cache.worklog;
using eos.core.tempo.requests;
using eos.tempo;

namespace eos.core.tempo
{
  public class TempoInterface
  {
    private readonly TempoConfig _tempoConfig;
    private readonly Dictionary<string, Regex> _regexCache;
    private readonly TempoWorklogCacheManager _workLogCacheManager;

    public TempoInterface(Configuration configuration)
    {
      this._tempoConfig = configuration.Get<TempoConfig>();
      var tempoRequestManager = new TempoRequestsManager(configuration);
      var issueKeyResolver = new TempoIssueKeyResolver(configuration);
      this._workLogCacheManager = new TempoWorklogCacheManager(configuration, tempoRequestManager, issueKeyResolver);
      this._regexCache = this.BuildRegexCache(configuration);
    }

    private Dictionary<string, Regex> BuildRegexCache(Configuration configuration)
    {
      var cache = new Dictionary<string, Regex>();
      if (_tempoConfig.AggregationConfig != null)
      {
        foreach (var configItem in _tempoConfig.AggregationConfig)
        {
          if (!cache.ContainsKey(configItem.Match))
          {
            cache.Add(configItem.Match, new Regex(configItem.Match, RegexOptions.Compiled | RegexOptions.IgnoreCase));
          }
        }
      }
      return cache;
    }

    public async Task UpdateMonth(int year, int month)
    {
      await this._workLogCacheManager.ForceReCache(new TempoWorklogCacheKey { Year = year, Month = month });
    }

    public async Task InitCache(DateTime from)
    {
      var now = DateTime.Today;
      var rangeStart = new DateTime(from.Year, from.Month, 1);
      while (true)
      {
        if (rangeStart.Year > now.Year || (rangeStart.Year == now.Year && rangeStart.Month > now.Month))
        {
          Console.WriteLine("Done initializing the cache");
          break;
        }

        await this._workLogCacheManager.GetData(new TempoWorklogCacheKey(rangeStart));

        rangeStart = rangeStart.AddMonths(1);
      }
    }

    private async Task<List<TempoWorklogEntry>> LoadWorkLogCacheInRange(DateTime? from, DateTime? to)
    {
      if (!from.HasValue || !to.HasValue)
      {
        (DateTime min, DateTime max) = _workLogCacheManager.GetMinMaxRange();
        from ??= min;
        to ??= max;
      }

      var results = new List<TempoWorklogEntry>();
      int year = from.Value.Year;
      int month = from.Value.Month;
      while (true)
      {
        if (year > to.Value.Year || (year == to.Value.Year && month > to.Value.Month))
        {
          break;
        }

        results.AddRange(await _workLogCacheManager.GetData(new TempoWorklogCacheKey { Year = year, Month = month }));

        ++month;
        if (month > 12)
        {
          ++year;
          month = 1;
        }
      }

      return results;
    }

    private string FormatDay(DateTime? dateTime)
    {
      return dateTime.HasValue ? $"{dateTime.Value.Year:D4}-{dateTime.Value.Month:D2}-{dateTime.Value.Day:D2}" : null;
    }

    private async Task<List<TempoWorklogEntry>> FilterWorkLogEntries(string textFilter, string regexFilter, DateTime? from, DateTime? to)
    {
      var unfiltered = await LoadWorkLogCacheInRange(from, to);
      string fromFormatted = FormatDay(from);
      string toFormatted = FormatDay(to);
      var compiledRegexFilter = regexFilter != null ? new Regex(regexFilter, RegexOptions.Compiled) : null;

      return unfiltered
        .Where(entry =>
        {
          if (fromFormatted != null && string.Compare(fromFormatted, entry.Date, StringComparison.InvariantCulture) > 0)
          {
            return false;
          }

          if (toFormatted != null && string.Compare(toFormatted, entry.Date, StringComparison.InvariantCulture) < 0)
          {
            return false;
          }

          if (textFilter != null)
          {
            if (entry.Description.IndexOf(textFilter, StringComparison.InvariantCulture) == -1)
            {
              return false;
            }
          }

          if (compiledRegexFilter != null)
          {
            if (!compiledRegexFilter.IsMatch(entry.Description))
            {
              return false;
            }
          }

          return true;
        })
        .ToList();
    }

    public Task<List<TempoWorklogEntry>> GetWorkLogEntriesInRange(DateTime? from, DateTime? to)
    {
      return FilterWorkLogEntries(null, null, from, to);
    }

    public async Task ListWorkLogEntries(string textFilter, string regexFilter, DateTime? from, DateTime? to)
    {
      var filteredEntries = await FilterWorkLogEntries(textFilter, regexFilter, from, to);
      foreach (var entry in filteredEntries)
      {
        Console.WriteLine($"- {entry.Date} {(entry.Hours).ToString("N2", CultureInfo.InvariantCulture)}h {entry.Description}");
      }
    }

    private static readonly Regex IssueKeyRegex = new Regex(@"^([A-Z][A-Z0-9]+)-\d+", RegexOptions.Compiled);

    private string GetAggregationKey(TempoWorklogEntry entry)
    {
      // when configured, match the description and apply the first matching replacement
      if (this._tempoConfig.AggregationConfig != null)
      {
        foreach (var item in this._tempoConfig.AggregationConfig)
        {
          var regex = this._regexCache[item.Match];
          if (regex.IsMatch(entry.Description))
          {
            return regex.Replace(entry.Description, item.Replacement);
          }
        }

        return "?";
      }

      // default to the Jira project key prefix taken from the leading "<KEY> : ..." token
      var match = IssueKeyRegex.Match(entry.Description);
      return match.Success ? match.Groups[1].Value : "?";
    }

    public async Task Aggregate(string textFilter, string regexFilter, DateTime? from, DateTime? to)
    {
      var filteredEntries = await FilterWorkLogEntries(textFilter, regexFilter, from, to);
      decimal totalAmount = 0m;
      var amountPerProject = new Dictionary<string, decimal>();
      filteredEntries.ForEach(entry =>
      {
        string aggregationKey = this.GetAggregationKey(entry);
        totalAmount += entry.Hours;
        decimal sumSoFar = 0m;
        amountPerProject.TryGetValue(aggregationKey, out sumSoFar);
        sumSoFar += entry.Hours;
        amountPerProject[aggregationKey] = sumSoFar;
      });
      Console.WriteLine("Per project:");
      foreach (string project in amountPerProject.Keys.OrderBy(s => s))
      {
        decimal hours = amountPerProject[project];
        Console.WriteLine($"- {hours.ToString("N2", CultureInfo.InvariantCulture).PadLeft(7)}h {project}");
      }
      Console.WriteLine($"\nTotal: {totalAmount.ToString("N2", CultureInfo.InvariantCulture)}h");
    }

    public static void ParseMonth(string s, out int year, out int month)
    {
      if (Regex.Match(s, @"\d{4}-\d{2}").Success)
      {
        int[] date = s.Split("-").Select(v => int.Parse(v)).ToArray();
        year = date[0];
        month = date[1];
      }
      else if (Regex.Match(s, @"\d{2}.\d{4}").Success)
      {
        int[] date = s.Split(".").Select(v => int.Parse(v)).ToArray();
        year = date[1];
        month = date[0];
      }
      else
      {
        throw new Exception($"{s} is not in the yyyy-MM or MM.yyyy format");
      }
    }

    public static DateTime ParseDay(string s)
    {
      if (Regex.Match(s, @"^\d{4}-\d{2}-\d{2}(T.*$)?$").Success)
      {
        int[] date = s.Split("-").Select((s, i) => i == 2 ? s[..2] : s).Select(int.Parse).ToArray();
        return new DateTime(date[0], date[1], date[2]);
      }
      else if (Regex.Match(s, @"\d{2}.\d{2}.\d{4}").Success)
      {
        int[] date = s.Split(".").Select(int.Parse).ToArray();
        return new DateTime(date[2], date[1], date[0]);
      }
      else
      {
        throw new Exception($"{s} is not in the yyyy-MM-dd or dd.MM.yyyy format");
      }
    }
  }
}
