using DMAuth.Infrastructure.Security;
using FluentAssertions;

namespace DMAuth.Tests.Integration.Security;

/// <summary>
///		Integration tests for <see cref="BcryptPasswordHasher"/> against the real BCrypt library,
///		covering the dummy hash an unknown-email login verifies against.
/// </summary>
public class BcryptPasswordHasherTests
{
	private readonly BcryptPasswordHasher _hasher = new();

	[Fact]
	public void DummyHash_ComparedWithHashOfAPassword_HasTheSameWorkFactor()
	{
		// Arrange
		var passwordHash = _hasher.Hash("Secure1!");

		// Act
		var dummyHash = _hasher.DummyHash;

		// Assert
		ThroughThirdDollar(dummyHash.Value).Should().Be(ThroughThirdDollar(passwordHash.Value));
	}

	[Fact]
	public void DummyHash_ReadTwice_ReturnsTheSameValue()
	{
		// Arrange
		var firstRead = _hasher.DummyHash;

		// Act
		var secondRead = _hasher.DummyHash;

		// Assert
		secondRead.Value.Should().Be(firstRead.Value);
	}

	private static string ThroughThirdDollar(string hash)
	{
		var thirdDollarIndex = hash.IndexOf('$', hash.IndexOf('$', hash.IndexOf('$') + 1) + 1);

		return hash[..(thirdDollarIndex + 1)];
	}
}
