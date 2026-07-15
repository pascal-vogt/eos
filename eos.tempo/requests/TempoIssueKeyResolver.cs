using eos.core.configuration;
using eos.core.jira;
using eos.core.tempo.cache;
using eos.core.tempo.cache.issuekeys;
using eos.jira;

namespace eos.core.tempo.requests
{
  // Fills in the Project/Phase of worklog entries by turning Tempo's issue references into
  // Jira issue keys (e.g. PROJ-123). Tempo can be linked to a different Jira site than the one
  // in JiraConfig, so we resolve each issue against the host taken from its issue.self URL,
  // reusing the JiraConfig credentials (Atlassian API tokens are account-wide).
  public class TempoIssueKeyResolver
  {
    private readonly TempoIssueKeyCache _issueKeyCache;
    private readonly JiraConfig _jiraConfig;

    public TempoIssueKeyResolver(Configuration configuration)
    {
      this._issueKeyCache = new TempoIssueKeyCache(configuration);
      this._jiraConfig = configuration.Get<JiraConfig>();
    }

    public async Task ResolveAsync(List<TempoWorklogEntry> entries)
    {
      if (entries.Count == 0)
      {
        return;
      }

      // the persistent map is keyed by the issue.self URL (so ids from different Jira sites never collide)
      // and holds the description prefix to prepend, i.e. "KEY : Summary"
      var map = await this._issueKeyCache.GetData();

      var unresolved = entries
        .Where(e => !string.IsNullOrEmpty(e.IssueSelf) && !map.ContainsKey(e.IssueSelf))
        .GroupBy(e => e.IssueSelf)
        .Select(g => g.First())
        .ToList();

      if (unresolved.Count > 0 && !string.IsNullOrEmpty(this._jiraConfig.Login))
      {
        foreach (var siteGroup in unresolved.GroupBy(e => GetBaseUrl(e.IssueSelf)).Where(g => g.Key != null))
        {
          var jira = new JiraInterface(siteGroup.Key, this._jiraConfig.Login, this._jiraConfig.AccessToken);
          var resolved = await jira.GetIssueKeysByIdsAsync(siteGroup.Select(e => e.IssueId));
          foreach (var entry in siteGroup)
          {
            if (resolved.TryGetValue(entry.IssueId, out var issue))
            {
              map[entry.IssueSelf] = string.IsNullOrEmpty(issue.Summary) ? issue.Key : $"{issue.Key} : {issue.Summary}";
            }
          }
        }

        await this._issueKeyCache.SetData(DummyCacheKey.Instance, map);
      }

      foreach (var entry in entries)
      {
        if (!string.IsNullOrEmpty(entry.IssueSelf) && map.TryGetValue(entry.IssueSelf, out var prefix) && !string.IsNullOrEmpty(prefix))
        {
          entry.Description = $"{prefix} : {entry.Description}";
        }
      }
    }

    // turns "https://nexwork.atlassian.net/rest/api/2/issue/49128" into "https://nexwork.atlassian.net"
    private static string GetBaseUrl(string self)
    {
      int idx = self.IndexOf("/rest/", StringComparison.OrdinalIgnoreCase);
      return idx > 0 ? self.Substring(0, idx) : null;
    }
  }
}
