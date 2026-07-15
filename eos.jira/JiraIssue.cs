namespace eos.core.jira;

using System.Text.Json.Serialization;

public class JiraIssue
{
  [JsonPropertyName("key")]
  public string Key { get; set; }

  [JsonPropertyName("summary")]
  public string Summary { get; set; }

  [JsonPropertyName("logged")]
  public decimal? LoggedTimeInHours { get; set; }

  [JsonPropertyName("original")]
  public decimal? OriginalEstimateInHours { get; set; }

  [JsonPropertyName("remaining")]
  public decimal? RemainingEstimateInHours { get; set; }

  [JsonPropertyName("acceptanceCriteria")]
  public string AcceptanceCriteria { get; set; }

  [JsonPropertyName("description")]
  public string Description { get; set; }

  [JsonPropertyName("fixVersion")]
  public string FixVersion { get; set; }

  [JsonPropertyName("status")]
  public string Status { get; set; }

  [JsonPropertyName("resolution")]
  public string Resolution { get; set; }

  [JsonPropertyName("VertecPhase")]
  public string VertecPhase { get; set; }
}
