using System.Text.Json.Serialization;

namespace eos.core.jira;

public class JiraComplexObject
{
  [JsonPropertyName("type")]
  public string Type { get; set; }

  [JsonPropertyName("text")]
  public string Text { get; set; }

  [JsonPropertyName("marks")]
  public List<JiraMark> Marks { get; set; }

  [JsonPropertyName("attrs")]
  public JiraAttributes Attributes { get; set; }

  [JsonPropertyName("version")]
  public int? Version { get; set; }

  [JsonPropertyName("content")]
  public List<JiraComplexObject>? Content { get; set; }

  public override string ToString()
  {
    switch (Type)
    {
      case "emoji":
        switch (Attributes.Text)
        {
          case ":info:":
            return "ℹ️";
          case ":check_mark:":
            return "✅";
          case ":cross_mark:":
            return "❌";
          case ":warning:":
            return "⚠️";
          case "\ud83d\udc4e":
            return "👎";
          case ":question_mark:":
          case ":question:":
            return "❓";
          case ":plus:":
            return "➕";
          case ":minus:":
            return "➖";
          case "\ud83d\ude1e":
            return "☹️";
          case "\ud83d\ude42":
            return "☺️";
          case "\ud83d\udc4d":
            return "👍";
          default:
            return Attributes.Text;
        }
      case "text":
        var marks1 = new List<string>();
        var marks2 = new List<string>();
        if (Marks != null)
        {
          foreach (var mark in Marks)
          {
            switch (mark.Type)
            {
              case "link":
                marks1.Add("[");
                marks2.Add("]");
                break;
              case "strong":
                marks1.Add("*");
                marks2.Add("*");
                break;
              default:
                marks1.Add($"<{mark.Type}>");
                marks2.Add($"</{mark.Type}>");
                break;
            }
          }
        }

        if (marks1.Count > 0)
        {
          string prefix = string.Join(string.Empty, marks1);
          marks2.Reverse();
          string suffix = string.Join(string.Empty, marks2);
          return prefix + Text + suffix;
        }
        return Text;
      case "hardBreak":
        return "\n ";
      case "listItem":
        return "* " + (Content != null ? string.Join(string.Empty, Content.Select(o => o.ToString())) : string.Empty);
      case "doc":
        return (Content != null ? string.Join("\n\n", Content.Select(o => o.ToString())) : string.Empty);
      case "bulletList":
        return (Content != null ? string.Join("\n ", Content.Select(o => o.ToString())) : string.Empty);
      case "paragraph":
        return (Content != null ? string.Join(string.Empty, Content.Select(o => o.ToString())) : string.Empty);
      default:
        return string.Empty;
    }
  }
}