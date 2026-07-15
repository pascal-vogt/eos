namespace eos.core.vertec.requests
{
  using System;
  using System.Collections.Generic;

  // A single object returned by the Vertec REST API, flattened into string values keyed by member/alias name.
  // The values are materialized up-front (while the JsonDocument is still alive) so callers can read them after
  // the document is disposed. The dictionary is case-insensitive because Vertec echoes back its own canonical
  // casing for member names regardless of how they were requested.
  public class VertecResultObject
  {
    public Dictionary<string, string?> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
  }
}
