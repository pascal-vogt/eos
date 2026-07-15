using eos.core;
using eos.core.tempo;
using Microsoft.Extensions.DependencyInjection;

namespace eos.tempo;

public class TempoPlugin : IPlugin
{
  public Task InitializeAsync(IServiceCollection serviceCollection)
  {
    serviceCollection.AddSingleton<IArgumentProcessor, TempoArgumentsProcessor>();
    return Task.CompletedTask;
  }

  public Type? GetPluginConfigType() => typeof(TempoConfig);
}
