using DMAuth.Domain.ValueObjects;

namespace DMAuth.Application.Common.Interfaces;

/// <summary>
///		Provides password hashing and verification operations.
/// </summary>
public interface IPasswordHasher
{
	/// <summary>
	///		A hash of a value no caller supplies, produced by the same hasher and work factor as
	///		<see cref="Hash"/>.
	///		Verify against it when no stored hash exists, so that path costs the same as a real
	///		verification.
	/// </summary>
	public HashedPassword DummyHash { get; }

	/// <summary>
	///		Hashes a plain-text password and returns a typed value object.
	/// </summary>
	/// <param name="password">
	///		The plain-text password to hash.
	/// </param>
	public HashedPassword Hash(string password);

	/// <summary>
	///		Verifies a plain-text password against a stored hashed password.
	/// </summary>
	/// <param name="password">
	///		The plain-text password to verify.
	/// </param>
	/// <param name="hashedPassword">
	///		The stored hashed password to verify against.
	/// </param>
	public bool Verify(
		string password,
		HashedPassword hashedPassword);
}
