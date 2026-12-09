using System.Security.Cryptography;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Domain.ValueObjects;

namespace DMAuth.Infrastructure.Security;

/// <summary>
///		BCrypt implementation of <see cref="IPasswordHasher"/> with a work factor of 12.
/// </summary>
public sealed class BcryptPasswordHasher
	: IPasswordHasher
{
	private const int WorkFactor = 12;

	/// <summary>
	///		Creates the hasher and computes its <see cref="DummyHash"/> once, from a random input
	///		generated at run time.
	/// </summary>
	public BcryptPasswordHasher()
	{
		var dummyPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

		DummyHash = Hash(dummyPassword);
	}

	/// <inheritdoc />
	public HashedPassword DummyHash { get; }

	/// <inheritdoc />
	public HashedPassword Hash(string password) =>
		new(BCrypt.Net.BCrypt.HashPassword(
			password,
			WorkFactor));

	/// <inheritdoc />
	public bool Verify(
		string password,
		HashedPassword hashedPassword) =>
		BCrypt.Net.BCrypt.Verify(
			password,
			hashedPassword.Value);
}
