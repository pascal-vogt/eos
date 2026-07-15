using System.Text.Json.Serialization;

namespace eos.core.jira;

public class JiraOption
{
  [JsonPropertyName("value")]
  public string Value { get; set; }

  [JsonPropertyName("child")]
  public JiraOption Child { get; set; }

  public override string ToString()
  {
    return Value + (Child != null ? " > " + Child : string.Empty);
  }
}
