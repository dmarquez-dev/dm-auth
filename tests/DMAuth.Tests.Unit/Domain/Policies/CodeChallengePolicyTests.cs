using DMAuth.Domain.Policies;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Domain.Policies;

public class CodeChallengePolicyTests
{
	private const string ValidChallenge = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQ"; // 43 chars

	[Fact]
	public void Validate_WithValidChallenge_ReturnsCompliant()
	{
		// Arrange
		var challenge = ValidChallenge;

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeTrue();
		result.Violations.Should().BeEmpty();
	}

	[Fact]
	public void Validate_With43CharactersUsingHyphenUnderscoreLettersAndDigits_ReturnsCompliant()
	{
		// Arrange
		var challenge = "abcXYZ0123456789-_" + new string('m', 25); // 18 + 25 = 43 chars

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		challenge.Length.Should().Be(43);
		result.IsCompliant.Should().BeTrue();
		result.Violations.Should().BeEmpty();
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void Validate_WithEmptyOrWhitespace_ReturnsNonCompliant(string value)
	{
		// Arrange
		var challenge = value;

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("cannot be empty"));
	}

	[Fact]
	public void Validate_WithChallengeTooShort_ReturnsNonCompliant()
	{
		// Arrange
		var challenge = new string('a', 42); // one below the exact length

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("exactly 43 characters"));
	}

	[Fact]
	public void Validate_With44CharacterBase64UrlChallenge_ReturnsNonCompliant()
	{
		// Arrange
		var challenge = "Ab9-_" + new string('a', 39); // 5 + 39 = 44 chars, all Base64url

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		challenge.Length.Should().Be(44);
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("exactly 43 characters"));
	}

	[Fact]
	public void Validate_With128CharacterChallenge_ReturnsNonCompliant()
	{
		// Arrange
		var challenge = new string('a', 128);

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("exactly 43 characters"));
	}

	[Fact]
	public void Validate_WithChallengeTooLong_ReturnsNonCompliant()
	{
		// Arrange
		var challenge = new string('a', 129);

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("exactly 43 characters"));
	}

	[Fact]
	public void Validate_With43CharacterChallengeContainingPeriod_ReturnsNonCompliant()
	{
		// Arrange
		var challenge = new string('a', 42) + "."; // 43 chars, period is not Base64url

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("Base64url characters"));
	}

	[Fact]
	public void Validate_WithInvalidBase64UrlChars_ReturnsNonCompliant()
	{
		// Arrange
		var challenge = new string('a', 42) + "+"; // 43 chars, invalid '+'

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("Base64url characters"));
	}

	[Fact]
	public void Validate_WithInvalidBase64UrlChars_ReturnsViolationNotListingPeriod()
	{
		// Arrange
		var challenge = new string('a', 42) + "+"; // 43 chars, invalid '+'

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("Base64url characters"));
		result.Violations.Should().AllSatisfy(violation =>
			violation.Should().NotContain("'.'"));
	}

	[Fact]
	public void Validate_WithTooShortAndInvalidChars_ReturnsBothViolations()
	{
		// Arrange
		var challenge = "a+"; // too short and contains invalid char

		// Act
		var result = CodeChallengePolicy.Validate(challenge);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().HaveCount(2);
		result.Violations.Should().Contain(violation => violation.Contains("exactly 43 characters"));
		result.Violations.Should().Contain(violation => violation.Contains("Base64url characters"));
	}
}
