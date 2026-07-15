using eos.core.configuration;
using eos.core.tempo.cache;

namespace eos.core.tempo.cache.issuekeys
{
  // Persistent map of Tempo issue id (as string) -> Jira issue key (e.g. "PROJ-123").
  // Stored as tempo-issue-keys.json so we don't have to re-query Jira on every sync.
  public class TempoIssueKeyCache : TempoKeylessCacheManager<Dictionary<string, string>>
  {
    public TempoIssueKeyCache(Configuration configuration)
      : base(configuration, "issue keys") { }

    public override string GetFileName()
    {
      return "tempo-issue-keys.json";
    }

    public override Task<Dictionary<string, string>> LoadDataRemotely()
    {
      // there is no remote source for the whole map; start empty and fill it on demand
      return Task.FromResult(new Dictionary<string, string>());
    }
  }
}
