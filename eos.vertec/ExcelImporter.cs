using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace eos.core.vertec;

public class ExcelImporter
{
  private static readonly Regex DateRangeRegex = new(@"(\d{2}-\d{2}-\d{4})-(\d{2}-\d{2}-\d{4})");

  public static (DateTime from, DateTime to, List<WorkLogEntry> entries) Import(string filePath)
  {
    var fileName = Path.GetFileNameWithoutExtension(filePath);
    var (from, to) = ParseDateRange(fileName);
    var entries = ReadEntries(filePath);

    return (from, to, entries);
  }

  private static (DateTime from, DateTime to) ParseDateRange(string fileName)
  {
    var match = DateRangeRegex.Match(fileName);
    if (!match.Success)
    {
      throw new Exception($"Could not parse date range from filename: {fileName}. Expected format like '01-03-2026-24-03-2026'.");
    }

    var from = ParseDate(match.Groups[1].Value);
    var to = ParseDate(match.Groups[2].Value);
    return (from, to);
  }

  private static DateTime ParseDate(string s)
  {
    var parts = s.Split('-').Select(int.Parse).ToArray();
    return new DateTime(parts[2], parts[1], parts[0]); // dd-MM-yyyy
  }

  private static List<WorkLogEntry> ReadEntries(string filePath)
  {
    var entries = new List<WorkLogEntry>();

    using var workbook = new XLWorkbook(filePath);
    var worksheet = workbook.Worksheets.First();

    var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;

    for (int row = 4; row <= lastRow; row++)
    {
      var projektCell = worksheet.Cell(row, 1); // A - Projekt
      if (projektCell.IsEmpty())
        continue;

      var entry = new WorkLogEntry
      {
        Project = projektCell.GetString(),
        Phase = worksheet.Cell(row, 2).GetString(), // B - Phase
        Date = FormatDate(worksheet.Cell(row, 3).GetDateTime()), // C - Datum
        Description = worksheet.Cell(row, 5).GetString(), // E - Text
        Hours = (decimal)worksheet.Cell(row, 8).GetDouble(), // H - Aufwand
        CreaDate = FormatDateTime(worksheet.Cell(row, 15).GetDateTime()), // O - CreaDate
      };

      entries.Add(entry);
    }

    return entries;
  }

  private static string FormatDate(DateTime dt)
  {
    return $"{dt.Year:D4}-{dt.Month:D2}-{dt.Day:D2}";
  }

  private static string FormatDateTime(DateTime dt)
  {
    return $"{dt.Year:D4}-{dt.Month:D2}-{dt.Day:D2}T{dt.Hour:D2}:{dt.Minute:D2}:{dt.Second:D2}";
  }
}
