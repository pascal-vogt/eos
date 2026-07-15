namespace eos.cli.options
{
  using CommandLine;

  [Verb("tempo")]
  public class TempoOptions
  {
    [Option("init", HelpText = "Initializes the Tempo cache from the --from start date up to today")]
    public bool InitCache { get; set; }

    [Option("update-month", HelpText = "Updates a single month of the Tempo cache (needs a month in the yyyy-MM format or MM.yyyy format)")]
    public string CachedMonthToUpdate { get; set; }

    [Option("text", HelpText = "Text filter")]
    public string Text { get; set; }

    [Option("regex", HelpText = "Regex filter")]
    public string Regex { get; set; }

    [Option("from", HelpText = "Lower bound date (dd.MM.yyyy or yyyy-MM-dd); also the start date for --init")]
    public string From { get; set; }

    [Option("to", HelpText = "Upper bound date (dd.MM.yyyy or yyyy-MM-dd)")]
    public string To { get; set; }

    [Option("today", HelpText = "Restrict the date range to today")]
    public bool Today { get; set; }

    [Option("current-month", HelpText = "Restrict the date range to the current month")]
    public bool CurrentMonth { get; set; }

    [Option("list", HelpText = "Lists worklog entries from the cache (filterable with --text/--regex)")]
    public bool List { get; set; }

    [Option("aggregate", HelpText = "Aggregates worklog hours per project (filterable with --text/--regex)")]
    public bool Aggregate { get; set; }
  }
}
