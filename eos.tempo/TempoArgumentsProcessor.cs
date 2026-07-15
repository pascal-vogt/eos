using eos.cli.options;
using eos.core.configuration;

namespace eos.core.tempo;

public class TempoArgumentsProcessor : AbstractArgumentProcessor<TempoOptions>
{
  public override Type GetArgumentsType() => typeof(TempoOptions);

  protected override async Task ProcessArgumentsAsync(TempoOptions o)
  {
    var config = await Configuration.Load();
    var tempo = new TempoInterface(config);

    DateTime? from = null;
    if (o.From != null)
    {
      from = TempoInterface.ParseDay(o.From);
    }

    DateTime? to = null;
    if (o.To != null)
    {
      to = TempoInterface.ParseDay(o.To);
    }

    if (o.Today)
    {
      from = DateTime.Today;
      to = DateTime.Today;
    }

    if (o.CurrentMonth)
    {
      var today = DateTime.Today;
      from = new DateTime(today.Year, today.Month, 1);
      to = today;
    }

    if (o.InitCache)
    {
      if (from == null)
      {
        Console.WriteLine("Tempo --init requires a start date, e.g. --from 2026-01-01");
        return;
      }

      await tempo.InitCache(from.Value);
    }
    else if (o.CachedMonthToUpdate != null)
    {
      TempoInterface.ParseMonth(o.CachedMonthToUpdate, out int year, out int month);

      await tempo.UpdateMonth(year, month);
    }
    else if (o.List)
    {
      await tempo.ListWorkLogEntries(o.Text, o.Regex, from, to);
    }
    else if (o.Aggregate)
    {
      await tempo.Aggregate(o.Text, o.Regex, from, to);
    }
  }
}
