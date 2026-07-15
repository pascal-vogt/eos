namespace eos.core.jira;

using System.Text.Json.Serialization;

public class JiraUser
{
  [JsonPropertyName("displayName")]
  public string DisplayName { get; set; }
}
