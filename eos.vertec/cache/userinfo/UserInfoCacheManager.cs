namespace eos.core.vertec.cache.userinfo
{
  using System.Linq;
  using System.Threading.Tasks;
  using configuration;
  using requests;

  public class UserInfoCacheManager : VertecKeylessCacheManager<UserInfo>
  {
    private readonly VertecRequestsManager _vertecRequestsManager;

    public UserInfoCacheManager(Configuration configuration, VertecRequestsManager vertecRequestsManager)
      : base(configuration, "user info")
    {
      this._vertecRequestsManager = vertecRequestsManager;
    }

    public override string GetFileName()
    {
      return "userinfo.json";
    }

    public override async Task<UserInfo> LoadDataRemotely()
    {
      var results = await this._vertecRequestsManager.Query("/functions/currentuser", members: new[] { "eintrittPer" });

      var user = results.FirstOrDefault();
      if (user != null && user.Values.TryGetValue("eintrittPer", out var eintrittPer))
      {
        return new UserInfo { FirstWorkDay = eintrittPer };
      }

      return null;
    }
  }
}
