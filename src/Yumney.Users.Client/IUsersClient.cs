namespace SmartSolutionsLab.Yumney.Users.Client;

public interface IUsersClient
{
	Task<IReadOnlyList<string>> GetMyStaplesAsync(CancellationToken cancellationToken = default);

	Task<UsersProfileResponse?> GetMyProfileAsync(CancellationToken cancellationToken = default);
}
