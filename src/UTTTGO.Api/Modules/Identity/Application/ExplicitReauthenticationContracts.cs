namespace UTTTGO.Api.Modules.Identity.Application;

public interface IExplicitReauthenticationStore
{
    Task MarkAsync(string accessToken, long expiresIn, CancellationToken cancellationToken);
    Task<bool> IsRecentAsync(string accessToken, CancellationToken cancellationToken);
}
