namespace eos.tempo;

public class TempoAggregationConfigItem
{
  public string? Key { get; set; }
  public string? Match { get; set; }
  public string? Replacement { get; set; }
}

public class TempoConfig
{
  public string? BaseUrl { get; set; } = "https://api.tempo.io/4";
  public string? ApiToken { get; set; }
  public string? AuthorAccountId { get; set; } // Atlassian account id; when set, only this user's worklogs are fetched
  public string? CacheLocation { get; set; }
  public List<TempoAggregationConfigItem>? AggregationConfig { get; set; }
}
