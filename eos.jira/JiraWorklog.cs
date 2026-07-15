namespace eos.core.jira;

using System.Text.Json.Serialization;

public class JiraWorklog
{
  [JsonPropertyName("key")]
  public string Key { get; set; }

  [JsonPropertyName("date")]
  public string Date { get; set; }

  [JsonPropertyName("user")]
  public string User { get; set; }

  [JsonPropertyName("timeInSeconds")]
  public long TimeInSeconds { get; set; }
}
