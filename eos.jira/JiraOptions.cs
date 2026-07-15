namespace eos.cli.options;

using CommandLine;

[Verb("jira")]
public class JiraOptions
{
  [Option("snapshot", HelpText = "Snapshot a project identified by a project key")]
  public string Snapshot { get; set; }

  [Option(
    "snapshot-work-logs",
    HelpText = "Gets work log entries based on the tasks that had changes between snapshots. The used snapshots default to the two most recent ones"
  )]
  public bool SnapshotWorkLogs { get; set; }

  [Option("daily-activity-chart", HelpText = "Makes a chart from worklog entries.")]
  public bool DailyActivityChart { get; set; }

  [Option("burnup", HelpText = "Makes a burnup chart from worklog entries.")]
  public bool BurnUp { get; set; }

  [Option("project", HelpText = "Restrict to a project.")]
  public string Project { get; set; }

  [Option("version", HelpText = "Restrict to a version.")]
  public string Version { get; set; }

  [Option("phase", HelpText = "Restrict to a phase.")]
  public string Phase { get; set; }

  [Option("author-filter", HelpText = "Filter by user (regex).")]
  public string FilterByUser { get; set; }

  [Option("from", HelpText = "Name the older of two snapshots. Can be \"2023-04-26T19-30-15Z\" or \"2023-04-25\" if that prefix is unique enough")]
  public string From { get; set; }

  [Option(
    "to",
    HelpText = "Name the more recent of two snapshots. Can be \"2023-04-26T19-30-15Z\" or \"2023-04-25\" if that prefix is unique enough"
  )]
  public string To { get; set; }
}
