namespace eos.core.vertec.cache.holidays
{
  using System.Collections.Generic;
  using System.Linq;
  using System.Threading.Tasks;
  using configuration;
  using requests;

  public class HolidayEntryCacheManager : VertecKeylessCacheManager<List<HolidayEntry>>
  {
    private readonly VertecRequestsManager _vertecRequestsManager;

    public HolidayEntryCacheManager(Configuration configuration, VertecRequestsManager vertecRequestsManager)
      : base(configuration, "holidays")
    {
      this._vertecRequestsManager = vertecRequestsManager;
    }

    public override string GetFileName()
    {
      return "holidays.json";
    }

    public override async Task<List<HolidayEntry>> LoadDataRemotely()
    {
      var results = await _vertecRequestsManager.Query("/objects/abwesenheit", members: new[] { "datum", "bisDatum", "beschreibung" });

      var entries = new List<HolidayEntry>();
      foreach (var result in results)
      {
        var entry = new HolidayEntry();
        entries.Add(entry);

        if (result.Values.TryGetValue("datum", out var datum))
        {
          entry.FromDate = datum; // yyyy-MM-dd format
        }
        if (result.Values.TryGetValue("bisDatum", out var bisDatum))
        {
          entry.ToDate = bisDatum; // yyyy-MM-dd format
        }
        if (result.Values.TryGetValue("beschreibung", out var beschreibung))
        {
          entry.Name = beschreibung;
        }
      }

      return entries.OrderBy(o => o.FromDate).ThenBy(o => o.ToDate).ToList();
    }
  }
}
