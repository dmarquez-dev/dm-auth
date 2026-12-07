using DMAuth.Domain.Exceptions;

namespace DMAuth.Domain.Entities.AuthorizationCode;

public partial class AuthorizationCode
{
	/// <summary>
	///		Marks this authorization code as consumed, preventing reuse.
	/// </summary>
	/// <exception cref="DomainException">
	///		Thrown when the code has already been used.
	/// </exception>
	public void MarkAsUsed()
	{
		DomainException.ThrowIf(
			UsedAt.HasValue,
			"Authorization code has already been used.");

		UsedAt = DateTimeOffset.UtcNow;
	}

	/// <summary>
	///		Revokes this authorization code, so it can no longer be exchanged for tokens.
	///		Does not change when the code was used or when it expires.
	/// </summary>
	/// <exception cref="DomainException">
	///		Thrown when the code has already been revoked.
	/// </exception>
	public void Revoke()
	{
		DomainException.ThrowIf(
			RevokedAt.HasValue,
			"Authorization code is already revoked.");

		RevokedAt = DateTimeOffset.UtcNow;
	}
}
