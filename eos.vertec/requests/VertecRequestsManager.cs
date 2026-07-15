using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using eos.core.configuration;
using eos.vertec;

namespace eos.core.vertec.requests
{
  public class VertecRequestsManager
  {
    private readonly VertecConfig _vertecConfig;
    private readonly HttpClient _httpClient;
    private readonly string _restBase;
    private string? _apiToken;
    private long? _currentUserId;

    public VertecRequestsManager(Configuration configuration)
    {
      this._vertecConfig = configuration.Get<VertecConfig>();
      this._httpClient = new HttpClient();
      this._restBase = $"{this._vertecConfig.BaseUrl}/api/webservice/REST";
    }

    private void EnsureAuthenticated()
    {
      if (this._apiToken == null)
      {
        this._apiToken = GetVertecApiToken();
        this._httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", this._apiToken);
      }
    }

    // The REST API identifies the caller by the API token, so all per-user queries are anchored on the
    // current user's object id (cached for the lifetime of the process).
    public async Task<long> GetCurrentUserId()
    {
      if (this._currentUserId.HasValue)
      {
        return this._currentUserId.Value;
      }

      this.EnsureAuthenticated();

      using var response = await this._httpClient.GetAsync($"{this._restBase}/functions/currentuser");
      response.EnsureSuccessStatusCode();
      await using var stream = await response.Content.ReadAsStreamAsync();
      using var doc = await JsonDocument.ParseAsync(stream);

      var root = doc.RootElement;
      var user = root.ValueKind == JsonValueKind.Array ? root[0] : root;
      if (!user.TryGetProperty("objid", out var objId))
      {
        throw new Exception("Vertec /functions/currentuser response did not contain an objid");
      }

      this._currentUserId = objId.ValueKind == JsonValueKind.Number ? objId.GetInt64() : long.Parse(objId.GetString()!);
      return this._currentUserId.Value;
    }

    // Runs a GET against the REST API and returns the result objects with their members already stringified.
    //   path        e.g. "/objects/projektbearbeiter/1588" or "/objects/abwesenheit" or "/functions/currentuser"
    //   ocl         optional OCL expression evaluated in the context of the addressed object(s)
    //   members     fields to include (mapped to result_members)
    //   expressions aliased OCL expressions (mapped to result_ocl:<alias>=<expr>)
    public async Task<List<VertecResultObject>> Query(
      string path,
      string? ocl = null,
      IEnumerable<string>? members = null,
      IEnumerable<KeyValuePair<string, string>>? expressions = null
    )
    {
      this.EnsureAuthenticated();

      string url = this.BuildUrl(path, ocl, members, expressions);

      using var response = await this._httpClient.GetAsync(url);
      response.EnsureSuccessStatusCode();
      await using var stream = await response.Content.ReadAsStreamAsync();
      using var doc = await JsonDocument.ParseAsync(stream);

      return Materialize(doc.RootElement);
    }

    private string BuildUrl(string path, string? ocl, IEnumerable<string>? members, IEnumerable<KeyValuePair<string, string>>? expressions)
    {
      var sb = new StringBuilder($"{this._restBase}{path}");
      char separator = '?';

      if (!string.IsNullOrEmpty(ocl))
      {
        sb.Append(separator).Append("ocl=").Append(Uri.EscapeDataString(ocl));
        separator = '&';
      }

      if (members != null)
      {
        var memberList = members.ToList();
        if (memberList.Count > 0)
        {
          sb.Append(separator).Append("result_members=").Append(Uri.EscapeDataString(string.Join(",", memberList)));
          separator = '&';
        }
      }

      if (expressions != null)
      {
        foreach (var expression in expressions)
        {
          sb.Append(separator)
            .Append("result_ocl:")
            .Append(Uri.EscapeDataString(expression.Key))
            .Append('=')
            .Append(Uri.EscapeDataString(expression.Value));
          separator = '&';
        }
      }

      return sb.ToString();
    }

    private static List<VertecResultObject> Materialize(JsonElement root)
    {
      var results = new List<VertecResultObject>();

      // A collection query returns an array; a single-object query (e.g. currentuser) returns an object.
      // Some Vertec versions wrap the array in a "data" property, so handle that defensively.
      if (root.ValueKind == JsonValueKind.Array)
      {
        foreach (var element in root.EnumerateArray())
        {
          results.Add(ToResultObject(element));
        }
      }
      else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
      {
        foreach (var element in data.EnumerateArray())
        {
          results.Add(ToResultObject(element));
        }
      }
      else if (root.ValueKind == JsonValueKind.Object)
      {
        results.Add(ToResultObject(root));
      }

      return results;
    }

    private static VertecResultObject ToResultObject(JsonElement element)
    {
      var result = new VertecResultObject();
      if (element.ValueKind == JsonValueKind.Object)
      {
        foreach (var property in element.EnumerateObject())
        {
          result.Values[property.Name] = StringifyValue(property.Value);
        }
      }

      return result;
    }

    // Members can be strings (text, dates) or numbers (minutenInt). Normalize everything to a string so callers
    // can keep treating values the way they treated XML InnerText.
    private static string? StringifyValue(JsonElement element)
    {
      return element.ValueKind switch
      {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Null => null,
        JsonValueKind.Object or JsonValueKind.Array => element.GetRawText(),
        _ => element.GetRawText(),
      };
    }

    public static string GetVertecApiToken()
    {
      return ReadSecret("Vertec API token:");
    }

    private static string ReadSecret(string prompt)
    {
      var secret = new StringBuilder();
      Console.Write(prompt);
      ConsoleKeyInfo key;

      do
      {
        key = Console.ReadKey(true);

        if (!char.IsControl(key.KeyChar))
        {
          secret.Append(key.KeyChar);
        }
        else
        {
          if (key.Key == ConsoleKey.Backspace && secret.Length > 0)
          {
            secret.Remove(secret.Length - 1, 1);
          }
        }
      } while (key.Key != ConsoleKey.Enter);
      Console.WriteLine();
      return secret.ToString();
    }
  }
}
