using System.Text.Json.Serialization;

namespace eos.core.jira;

public class JiraAttributes
{
  [JsonPropertyName("shortName")]
  public string ShortName { get; set; }

  [JsonPropertyName("id")]
  public string Id { get; set; }

  [JsonPropertyName("text")]
  public string Text { get; set; }
}
