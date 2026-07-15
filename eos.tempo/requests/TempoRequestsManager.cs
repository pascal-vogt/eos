using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using eos.core.configuration;
using eos.tempo;

namespace eos.core.tempo.requests
{
  public class TempoRequestsManager
  {
    private readonly TempoConfig _tempoConfig;
    private readonly HttpClient _httpClient;

    public TempoRequestsManager(Configuration configuration)
    {
      this._tempoConfig = configuration.Get<TempoConfig>();
      this._httpClient = new HttpClient();
      this._httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", this._tempoConfig.ApiToken);
    }

    public async Task<List<TempoWorklogEntry>> GetWorklogs(DateTime from, DateTime to)
    {
      string fromStr = $"{from.Year:D4}-{from.Month:D2}-{from.Day:D2}";
      string toStr = $"{to.Year:D4}-{to.Month:D2}-{to.Day:D2}";
      var result = new List<TempoWorklogEntry>();

      // when an author is configured, use Tempo's per-user endpoint so only that user's worklogs are returned
      string path = string.IsNullOrEmpty(this._tempoConfig.AuthorAccountId) ? "/worklogs" : $"/worklogs/user/{this._tempoConfig.AuthorAccountId}";
      string? url = $"{this._tempoConfig.BaseUrl}{path}?from={fromStr}&to={toStr}&limit=1000&offset=0";
      while (url != null)
      {
        using var response = await this._httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var root = doc.RootElement;

        foreach (var worklog in root.GetProperty("results").EnumerateArray())
        {
          long seconds = worklog.GetProperty("timeSpentSeconds").GetInt64();
          var issue = worklog.GetProperty("issue");
          long issueId = issue.GetProperty("id").GetInt64();
          string issueSelf = issue.TryGetProperty("self", out var self) ? self.GetString() ?? "" : "";
          string startTime = worklog.TryGetProperty("startTime", out var st) ? st.GetString() ?? "" : "";
          string span = FormatSpan(startTime, seconds);

          result.Add(
            new TempoWorklogEntry
            {
              IssueId = issueId,
              IssueSelf = issueSelf,
              Date = worklog.GetProperty("startDate").GetString(),
              Hours = seconds / 3600m,
              Description = worklog.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "",
              CreaDate = worklog.TryGetProperty("createdAt", out var createdAt) ? createdAt.GetString() ?? "" : "",
              TimeSpans = span != null ? new List<string> { span } : new List<string>(),
            }
          );
        }

        // follow the metadata.next link until there are no more pages
        url = null;
        if (
          root.TryGetProperty("metadata", out var metadata)
          && metadata.TryGetProperty("next", out var next)
          && next.ValueKind == JsonValueKind.String
        )
        {
          url = next.GetString();
        }
      }

      return result;
    }

    // turns a worklog's "HH:mm:ss" start time + duration into a "HH:mm-HH:mm" from->to span;
    // returns null when there is no usable start time. TotalHours (not .Hours) keeps a worklog
    // that runs past midnight unambiguous, e.g. "22:00-25:30" rather than wrapping to "22:00-01:30".
    private static string? FormatSpan(string startTime, long seconds)
    {
      if (!TimeSpan.TryParse(startTime, CultureInfo.InvariantCulture, out var start))
      {
        return null;
      }

      var end = start + TimeSpan.FromSeconds(seconds);
      return $"{(int)start.TotalHours:D2}:{start.Minutes:D2}-{(int)end.TotalHours:D2}:{end.Minutes:D2}";
    }
  }
}
