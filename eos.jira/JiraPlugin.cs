using eos.core;
using Microsoft.Extensions.DependencyInjection;

namespace eos.jira;

public class JiraPlugin : IPlugin
{
  public Task InitializeAsync(IServiceCollection serviceCollection)
  {
    serviceCollection.AddSingleton<IArgumentProcessor, JiraArgumentsProcessor>();
    return Task.CompletedTask;
  }

  public Type? GetPluginConfigType() => typeof(JiraConfig);
}
