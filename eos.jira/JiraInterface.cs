using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using eos.core.configuration;
using eos.jira;
using JiraApi.Api;
using JiraApi.Model;
using Microsoft.VisualBasic;
using Newtonsoft.Json.Linq;
using ScottPlot;

namespace eos.core.jira;

public class JiraInterface
{
  private readonly string _baseUrl;
  private readonly string _login;
  private readonly string _authToken;

  public JiraInterface(string baseUrl, string login, string authToken)
  {
    _baseUrl = baseUrl?.TrimEnd('/');
    _login = login;
    _authToken = authToken;
  }

  public void SelectEffectiveFromToRange(string fromOption, string toOption, JiraConfig config, out string effectiveFrom, out string effectiveTo)
  {
    var snapshotNames = this.GetSnapshotNames(config.SnapshotDirectory);
    if (snapshotNames.Count < 2)
    {
      throw new ApplicationException("Needs at least two snapshots");
    }

    effectiveFrom = snapshotNames.SkipLast(1).Last();
    effectiveTo = snapshotNames.Last();
    if (fromOption != null)
    {
      var candidates = snapshotNames.Where(n => n.StartsWith(fromOption)).ToList();
      if (candidates.Count != 1)
      {
        throw new ApplicationException("--from didn't match exactly one entry");
      }

      effectiveFrom = candidates.First();
    }

    if (toOption != null)
    {
      var candidates = snapshotNames.Where(n => n.StartsWith(toOption)).ToList();
      if (candidates.Count != 1)
      {
        throw new ApplicationException("--to didn't match exactly one entry");
      }

      effectiveTo = candidates.First();
    }
  }

  public async Task<List<JiraIssue>> GetProjectIssuesForSnapshotAsync(string projectKey)
  {
    return await GetIssuesByJqlAsync(
      $"project={projectKey} order by key",
      [
        "timespent",
        "timeoriginalestimate",
        "timeestimate",
        "customfield_10037",
        "description",
        "summary",
        "fixVersions",
        "status",
        "resolution",
        "customfield_10051",
      ]
    );
  }

  public async Task<Dictionary<long, (string Key, string Summary)>> GetIssueKeysByIdsAsync(IEnumerable<long> ids)
  {
    var result = new Dictionary<long, (string Key, string Summary)>();
    foreach (var batch in ids.Distinct().Chunk(100))
    {
      string jql = $"id in ({string.Join(',', batch)})";
      string nextPageToken = null;
      do
      {
        var page = await GetIssuesByJqlAsync(jql, 100, nextPageToken, new List<string> { "summary" });
        foreach (var bean in page.Issues)
        {
          if (long.TryParse(bean.Id, out long id))
          {
            string summary = bean.Fields != null && bean.Fields.TryGetValue("summary", out object s) ? s as string : null;
            result[id] = (bean.Key, summary ?? "");
          }
        }

        nextPageToken = page.NextPageToken;
      } while (nextPageToken != null);
    }

    return result;
  }

  public async Task<List<JiraIssue>> GetIssuesByJqlAsync(string jql, List<string> fields)
  {
    var results = new List<IssueBean>();
    const int limit = 100;
    string nextPageToken = null;
    do
    {
      var additionalResults = await GetIssuesByJqlAsync(jql, limit, nextPageToken, fields);
      results.AddRange(additionalResults.Issues);
      nextPageToken = additionalResults.NextPageToken;
    } while (nextPageToken != null);

    return results.Select(MapJiraIssue).ToList();
  }

  private static JiraIssue MapJiraIssue(IssueBean o)
  {
    var fixVersions = o.Fields.TryGetValue("fixVersions", out object fV) ? fV as JArray : null;
    long? remainingInSeconds = o.Fields.TryGetValue("timeestimate", out object te) ? (long?)te : null;
    long? originalInSeconds = o.Fields.TryGetValue("timeoriginalestimate", out object toe) ? (long?)toe : null;
    long? loggedTimeInSeconds = o.Fields.TryGetValue("timespent", out object ts) ? (long?)ts : null;
    string summary = o.Fields["summary"] as string;
    string description =
      o.Fields.TryGetValue("description", out object descriptionJObject) && descriptionJObject != null
        ? JsonSerializer.Deserialize<JiraComplexObject>(descriptionJObject.ToString()).ToString()
        : null;
    string acceptanceCriteria =
      o.Fields.TryGetValue("customfield_10051", out object acceptanceCriteriaJObject) && acceptanceCriteriaJObject != null
        ? JsonSerializer.Deserialize<JiraComplexObject>(acceptanceCriteriaJObject.ToString()).ToString()
        : null;
    string fixVersionJoined =
      fixVersions != null && fixVersions.Any() ? string.Join(',', fixVersions.Select(token => ((JObject)token)["name"].Value<string>())) : null;
    string status = ((JObject)o.Fields["status"])?["name"].Value<string>();
    string resolution = ((JObject)o.Fields["resolution"])?["name"].Value<string>();
    string vertecPhase =
      o.Fields.TryGetValue("customfield_10037", out object vertecPhaseJObject) && vertecPhaseJObject != null
        ? JsonSerializer.Deserialize<JiraOption>(vertecPhaseJObject.ToString()).ToString()
        : null;
    return new JiraIssue
    {
      Key = o.Key,
      Summary = summary,
      Description = description,
      AcceptanceCriteria = acceptanceCriteria,
      LoggedTimeInHours = (decimal?)loggedTimeInSeconds / (60 * 60),
      RemainingEstimateInHours = (decimal?)remainingInSeconds / (60 * 60),
      OriginalEstimateInHours = (decimal?)originalInSeconds / (60 * 60),
      FixVersion = fixVersionJoined,
      Status = status,
      Resolution = resolution,
      VertecPhase = vertecPhase,
    };
  }

  private async Task<PageOfWorklogs> GetWorkLogs(string key)
  {
    var api = new IssueWorklogsApi(
      new JiraApi.Client.Configuration
      {
        BasePath = _baseUrl,
        Username = _login,
        Password = _authToken,
      }
    );
    string url = $"{_baseUrl}/rest/api/latest/issue/{key}/worklog?startAt=0&maxResults=5000";

    return await api.GetIssueWorklogAsync(key, startAt: 0, maxResults: 5000);
  }

  private async Task<SearchAndReconcileResults> GetIssuesByJqlAsync(string jql, int limit, string nextPageToken, List<string> fields)
  {
    var api = new IssueSearchApi(
      new JiraApi.Client.Configuration
      {
        BasePath = _baseUrl,
        Username = _login,
        Password = _authToken,
      }
    );
    return await api.SearchAndReconsileIssuesUsingJqlAsync(jql, nextPageToken, maxResults: limit, fields: fields);
  }

  private string GetAuthorizationHeader()
  {
    string credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_login}:{_authToken}"));
    return $"Basic {credentials}";
  }

  public async Task SaveSnapshotAsync(string targetFolder, string projectName, List<JiraIssue> issues)
  {
    string jsonAsText = JsonSerializer.Serialize(
      issues,
      new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }
    );
    await File.WriteAllTextAsync(Path.Combine(targetFolder, projectName + ".json"), jsonAsText);
  }

  public List<string> GetSnapshotNames(string targetFolder)
  {
    return Directory
      .GetDirectories(targetFolder)
      .Select(Path.GetFileName)
      .Where(o => Regex.IsMatch(o, @"\d{4}-\d{2}-\d{2}T\d{2}-\d{2}-\d{2}Z$"))
      .OrderBy(o => o)
      .ToList();
  }

  public async Task SnapshotWorkLogsAsync(string targetFolder, string effectiveFrom, string effectiveTo)
  {
    var projectNames = this.GetProjectNames(targetFolder, effectiveFrom).Union(this.GetProjectNames(targetFolder, effectiveTo)).Distinct().ToList();

    List<JiraWorklog> allWorklogs;
    string worklogsPath = Path.Combine(targetFolder, "worklogs.json");
    if (File.Exists(worklogsPath))
    {
      allWorklogs = JsonSerializer.Deserialize<List<JiraWorklog>>(await File.ReadAllTextAsync(worklogsPath));
    }
    else
    {
      allWorklogs = new List<JiraWorklog>();
    }

    foreach (string projectName in projectNames)
    {
      var fromSnapshot = await this.LoadSnapshotAsync(targetFolder, effectiveFrom, projectName);
      var toSnapshot = await this.LoadSnapshotAsync(targetFolder, effectiveTo, projectName);

      var keys = fromSnapshot.Keys.Union(toSnapshot.Keys).Distinct().ToList();

      foreach (string key in keys)
      {
        fromSnapshot.TryGetValue(key, out var oldEntry);
        toSnapshot.TryGetValue(key, out var newEntry);

        if (this.GetLogged(oldEntry) != this.GetLogged(newEntry))
        {
          var worklogs = (await GetWorkLogs(key))
            .Worklogs.Select(o => new JiraWorklog
            {
              Key = key,
              Date = o.Started.Date.ToString("yyyy-MM-dd"),
              User = o.Author.DisplayName,
              TimeInSeconds = o.TimeSpentSeconds,
            })
            .GroupBy(o => new
            {
              o.Key,
              o.User,
              o.Date,
            })
            .Select(o => new JiraWorklog
            {
              Key = o.Key.Key,
              Date = o.Key.Date,
              User = o.Key.User,
              TimeInSeconds = o.Sum(v => v.TimeInSeconds),
            });
          allWorklogs.RemoveAll(o => o.Key == key);
          allWorklogs.AddRange(worklogs);
        }
      }
    }

    string jsonAsText = JsonSerializer.Serialize(
      allWorklogs.OrderBy(o => o.Date).ThenBy(o => o.Key).ThenBy(o => o.User),
      new JsonSerializerOptions { WriteIndented = true }
    );
    await File.WriteAllTextAsync(worklogsPath, jsonAsText);
  }

  private decimal GetLogged(JiraIssue? issue)
  {
    return issue?.LoggedTimeInHours ?? 0m;
  }

  private decimal GetScope(JiraIssue? issue)
  {
    return (issue?.RemainingEstimateInHours ?? 0m) + this.GetLogged(issue);
  }

  private async Task<Dictionary<string, JiraIssue>> LoadSnapshotAsync(string targetFolder, string timeStamp, string project)
  {
    string content = await File.ReadAllTextAsync(Path.Combine(Path.Combine(targetFolder, timeStamp), project + ".json"));
    return JsonSerializer.Deserialize<List<JiraIssue>>(content).ToDictionary(o => o.Key);
  }

  private List<string> GetProjectNames(string targetFolder, string timeStamp)
  {
    return Directory.GetFiles(Path.Combine(targetFolder, timeStamp)).Select(f => Path.GetFileName(f).Replace(".json", "")).OrderBy(o => o).ToList();
  }

  public async Task MakeDailyActivityChartAsync(string targetFolder, string from, string to, string filterByUser)
  {
    from = from.Split("T")[0];
    to = to.Split("T")[0];
    string worklogsPath = Path.Combine(targetFolder, "worklogs.json");
    var worklogs = JsonSerializer.Deserialize<List<JiraWorklog>>(await File.ReadAllTextAsync(worklogsPath));
    worklogs = worklogs
      .Where(worklog =>
        string.Compare(worklog.Date, from, StringComparison.InvariantCulture) > 0
        && string.Compare(worklog.Date, to, StringComparison.InvariantCulture) <= 0
      )
      .OrderBy(o => o.Date)
      .ToList();
    if (filterByUser != null)
    {
      worklogs = worklogs.Where(o => Regex.IsMatch(o.User, filterByUser)).ToList();
      Console.WriteLine($"Matched {string.Join(',', worklogs.Select(o => o.User).Distinct().ToList())}");
    }

    var projects = worklogs.Select(o => o.Key.Split("-")[0]).Distinct().OrderBy(v => v).ToList();

    var worklogsByDate = worklogs
      .GroupBy(o => o.Date)
      .Select(o => new
      {
        Date = o.Key,
        Values = o.Select(w => new { Project = w.Key.Split("-")[0], w.TimeInSeconds })
          .GroupBy(o => o.Project)
          .Select(g => new { Project = g.Key, TimeInSeconds = g.Sum(v => v.TimeInSeconds) })
          .ToDictionary(o => o.Project, o => o.TimeInSeconds),
      })
      .OrderBy(o => o.Date)
      .ToArray();
    string[] dates = worklogsByDate.Select(o => string.Join('.', o.Date.Split("-").Reverse())).ToArray();
    double[][] valuesBySeries = projects
      .Select(p => dates.Select((_, index) => worklogsByDate[index].Values.TryGetValue(p, out long t) ? t / 3600d : 0d).ToArray())
      .ToArray();

    MakeProjectActivityPlot1(dates, projects, valuesBySeries);
    MakeProjectActivityPlot2(dates, projects, valuesBySeries);
  }

  private static DateTime ParseDate(string s) // 04.10.2024
  {
    var regex0 = new Regex(@"^(\d{2})\.(\d{2})\.(\d{4})$");
    var match0 = regex0.Match(s);
    if (match0.Success)
    {
      int[] date = match0.Groups.Values.Skip(1).Select(g => g.Value).Select(int.Parse).ToArray();
      return new DateTime(date[2], date[1], date[0]);
    }

    throw new Exception($"{s} is not in the dd.MM.yyyy format");
  }

  private static void MakeProjectActivityPlot1(string[] dates, List<string> projects, double[][] valuesBySeries)
  {
    var plt = new Plot();
    IPalette palette = new ScottPlot.Palettes.Tsitsulin();
    plt.Add.Bars(
      dates
        .SelectMany(
          (_, dateIndex) =>
            projects.Select(
              (_, projectIndex) =>
                new Bar
                {
                  Position = dateIndex * dates.Length + projectIndex,
                  Value = valuesBySeries[projectIndex][dateIndex],
                  FillColor = palette.GetColor(projectIndex),
                }
            )
        )
        .ToArray()
    );
    plt.Legend.Alignment = Alignment.UpperRight;
    int projectIndex = 0;
    foreach (string project in projects)
    {
      plt.Legend.ManualItems.Add(new LegendItem { LabelText = project, FillColor = palette.GetColor(projectIndex) });
      ++projectIndex;
    }

    plt.Axes.SetLimits(bottom: 0);
    plt.SavePng("project_activity.png", 1200, 400);
  }

  private static void MakeProjectActivityPlot2(string[] dates, List<string> projects, double[][] valuesBySeries)
  {
    var plt = new Plot();
    IPalette palette = new ScottPlot.Palettes.Tsitsulin();
    var xs = dates.Select(ParseDate).ToArray();
    for (int projectIndex = 0; projectIndex < projects.Count; ++projectIndex)
    {
      double[] ys = valuesBySeries[projectIndex];
      int lastEnd = 0;
      int lastStart = 0;
      bool interrupted = true;
      for (int i = -2; i < ys.Length + 1; ++i)
      {
        double v0 = i >= 0 && i < ys.Length ? ys[i] : 0;
        double v1 = i + 1 >= 0 && i + 1 < ys.Length ? ys[i + 1] : 0;
        if (v0 == 0 && v1 == 0)
        {
          if (!interrupted)
          {
            interrupted = true;
            lastEnd = Math.Min(i, ys.Length - 1);
            plt.Add.Scatter(xs[lastStart..(lastEnd + 1)], ys[lastStart..(lastEnd + 1)], palette.GetColor(projectIndex));
          }
        }
        else
        {
          if (interrupted)
          {
            interrupted = false;
            lastStart = Math.Max(i, 0);
          }
        }
      }
    }

    plt.Legend.Alignment = Alignment.UpperRight;
    int projectIndex2 = 0;
    foreach (string project in projects)
    {
      plt.Legend.ManualItems.Add(new LegendItem { LabelText = project, FillColor = palette.GetColor(projectIndex2) });
      ++projectIndex2;
    }

    plt.Axes.SetLimits(bottom: 0);
    plt.Axes.DateTimeTicksBottom();
    plt.SavePng("project_activity2.png", 1200, 400);
  }

  public async Task MakeBurnUpAsync(string targetFolder, string fromWithTime, string toWithTime, string project, string version, string phase)
  {
    string mappingLocation = Path.Combine(targetFolder, "vertec_phases.json");
    var vertecPhases = new Dictionary<string, string>();
    if (File.Exists(mappingLocation))
    {
      using var reader = new StreamReader(mappingLocation);
      string json = await reader.ReadToEndAsync();
      vertecPhases = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
    }

    string from = fromWithTime.Split("T")[0];
    string to = toWithTime.Split("T")[0];

    var snapshotNames = GetSnapshotNames(targetFolder)
      .Where(n => string.Compare(n, from, StringComparison.InvariantCulture) >= 0 && string.Compare(n, to, StringComparison.InvariantCulture) <= 0)
      .ToList();
    var dates = new List<DateTime>();
    var valuesScope = new List<double>();
    var valuesLogged = new List<double>();
    foreach (string snapshotName in snapshotNames)
    {
      string[] projects = project != null ? new[] { project } : this.GetProjectNames(targetFolder, snapshotName).ToArray();
      decimal loggedTotal = 0m;
      decimal scopeTotal = 0m;
      foreach (string project2 in projects)
      {
        var issues = (await this.LoadSnapshotAsync(targetFolder, snapshotName, project2))
          .Values.Where(o =>
          {
            if (version != null && !$",{o.FixVersion},".Contains(version))
            {
              return false;
            }

            if (phase != null && o.VertecPhase != phase)
            {
              return false;
            }

            return true;
          })
          .ToList();

        decimal logged = issues.Select(this.GetLogged).Sum();
        decimal scope = issues.Select(this.GetScope).Sum();
        loggedTotal += logged;
        scopeTotal += scope;
      }

      var parsedTime = DateTime.ParseExact(snapshotName, "yyyy-MM-ddTHH-mm-ssZ", CultureInfo.InvariantCulture);
      dates.Add(parsedTime);
      valuesLogged.Add((double)loggedTotal);
      valuesScope.Add((double)scopeTotal);
    }

    var plt = new Plot();
    double[] datesAsDoubles = dates.Select(x => x.ToOADate()).ToArray();
    if (phase != null && vertecPhases.TryGetValue(phase, out string phaseName))
    {
      plt.Title(phaseName);
    }
    else if (project != null && version != null)
    {
      plt.Title(project + " " + version);
    }
    else if (project != null)
    {
      plt.Title(project);
    }

    plt.Add.Scatter(datesAsDoubles, valuesScope.ToArray()).LegendText = "Scope";
    plt.Add.Scatter(datesAsDoubles, valuesLogged.ToArray()).LegendText = "Logged";
    plt.Axes.DateTimeTicksBottom();
    plt.Legend.Alignment = Alignment.LowerLeft;
    plt.Axes.SetLimits(bottom: 0);
    plt.SavePng($"burn_up_{project?.ToLowerInvariant()}.png", 600, 400);
  }
}
