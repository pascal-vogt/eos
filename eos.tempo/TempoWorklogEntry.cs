using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace eos.core.tempo
{
  public class TempoWorklogEntry
  {
    public string Date { get; set; } // startDate "yyyy-MM-dd"

    public decimal Hours { get; set; } // timeSpentSeconds / 3600

    public string Description { get; set; } // "<issue key> : <tempo description>" once resolved

    public string CreaDate { get; set; } // createdAt

    // backup of the individual worklog from->to spans that were collapsed into this entry,
    // e.g. ["07:15-12:30", "13:00-15:45"]; lets lost Tempo worklogs be reconstructed from the cache.
    // the = new() initializer is retained by System.Text.Json when the property is absent, so old
    // cache files without this field deserialize to an empty list rather than null.
    public List<string> TimeSpans { get; set; } = new();

    // working fields used while fetching/resolving; not persisted to the cache files
    [JsonIgnore]
    public long IssueId { get; set; } // raw Tempo issue.id

    [JsonIgnore]
    public string IssueSelf { get; set; } // Tempo issue.self URL, e.g. https://<site>.atlassian.net/rest/api/2/issue/49128
  }
}
