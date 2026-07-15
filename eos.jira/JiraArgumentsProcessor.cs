using eos.cli.options;
using eos.core;
using eos.core.configuration;
using eos.core.jira;

namespace eos.jira;

public class JiraArgumentsProcessor : AbstractArgumentProcessor<JiraOptions>
{
  public override Type GetArgumentsType() => typeof(JiraOptions);

  protected override async Task ProcessArgumentsAsync(JiraOptions o)
  {
    var config = (await Configuration.Load()).Get<JiraConfig>();
    var jira = new JiraInterface(config.BaseUrl, config.Login, config.AccessToken);

    if (o.Snapshot != null)
    {
      string folderName = DateTime.UtcNow.ToString("O").Split(".")[0].Replace(":", "-") + "Z";
      string targetPath = Path.Join(config.SnapshotDirectory, folderName);
      Directory.CreateDirectory(targetPath);
      foreach (string projectKey in o.Snapshot.Split(","))
      {
        var issues = await jira.GetProjectIssuesForSnapshotAsync(projectKey);
        await jira.SaveSnapshotAsync(targetPath, projectKey, issues);
      }
    }

    if (o.SnapshotWorkLogs)
    {
      jira.SelectEffectiveFromToRange(o.From, o.To, config, out string from, out string to);
      Console.WriteLine($"Comparing {from} with {to}");

      await jira.SnapshotWorkLogsAsync(config.SnapshotDirectory, from, to);
    }

    if (o.DailyActivityChart)
    {
      jira.SelectEffectiveFromToRange(o.From, o.To, config, out string from, out string to);
      Console.WriteLine($"Comparing {from} with {to}");

      await jira.MakeDailyActivityChartAsync(config.SnapshotDirectory, from, to, o.FilterByUser);
    }

    if (o.BurnUp)
    {
      jira.SelectEffectiveFromToRange(o.From, o.To, config, out string from, out string to);
      Console.WriteLine($"Comparing {from} with {to}");

      await jira.MakeBurnUpAsync(config.SnapshotDirectory, from, to, o.Project, o.Version, o.Phase);
    }
  }
}
