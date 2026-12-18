namespace DMAuth.AspNetCore;

/// <summary>
///		The settings an app gives <see cref="DmAuthServiceCollectionExtensions.AddDmAuth"/> to sign
///		users in against DM Auth as a confidential client.
///		Every property defaults to <see langword="null"/>, so a configuration section that omits a
///		key binds to <see langword="null"/> and fails validation at registration.
/// </summary>
public sealed class DmAuthOptions
{
	/// <summary>
	///		Gets or sets DM Auth's issuer URL, for example <c>https://localhost:7259</c>.
	///		It must be an absolute URI whose scheme is <c>https</c>.
	/// </summary>
	public string? Authority { get; set; }

	/// <summary>
	///		Gets or sets the <c>client_id</c> DM Auth issued to the confidential client.
	/// </summary>
	public string? ClientId { get; set; }

	/// <summary>
	///		Gets or sets the client's secret.
	///		Supply it from user secrets or a key vault; never commit it.
	/// </summary>
	public string? ClientSecret { get; set; }
}
