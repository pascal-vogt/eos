using System.Text.Json.Serialization;

namespace eos.core.jira;

public class JiraMark
{
  [JsonPropertyName("type")]
  public string Type { get; set; }
}
