using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

/// <summary>
/// Keeps the tokens of a session on the server, encrypted, so the browser only holds a reference to them.
/// </summary>
/// <param name="cache">Cache shared by all gateway replicas.</param>
/// <param name="dataProtection">Source of the encryption keys.</param>
public sealed class DistributedTicketStore(IDistributedCache cache, IDataProtectionProvider dataProtection) : ITicketStore
{
	private const string KeyPrefix = "gateway:session:";
	private const int KeyLength = 32;

	private readonly IDataProtector protector = dataProtection.CreateProtector("Yumney.Gateway.Session");

	public async Task<string> StoreAsync(AuthenticationTicket ticket)
	{
		var key = KeyPrefix + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(KeyLength));
		await RenewAsync(key, ticket);
		return key;
	}

	public Task RenewAsync(string key, AuthenticationTicket ticket)
	{
		var content = protector.Protect(TicketSerializer.Default.Serialize(ticket));
		return cache.SetAsync(key, content, new DistributedCacheEntryOptions { AbsoluteExpiration = ticket.Properties.ExpiresUtc });
	}

	public async Task<AuthenticationTicket?> RetrieveAsync(string key)
	{
		var content = await cache.GetAsync(key);
		if (content is null) return null;

		try
		{
			return TicketSerializer.Default.Deserialize(protector.Unprotect(content));
		}
		catch (CryptographicException)
		{
			// Written with a key that no longer exists: the user signs in again.
			return null;
		}
	}

	public Task RemoveAsync(string key) => cache.RemoveAsync(key);
}
