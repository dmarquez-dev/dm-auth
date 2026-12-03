using DMAuth.Domain.Policies;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Domain.Policies;

public class CodeVerifierPolicyTests
{
	[Fact]
	public void Validate_With42CharacterVerifier_ReturnsNonCompliant()
	{
		// Arrange
		var verifier = new string('v', 42);

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("between 43 and 128 characters"));
	}

	[Fact]
	public void Validate_With43CharacterVerifier_ReturnsCompliant()
	{
		// Arrange
		var verifier = new string('v', 43);

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		result.IsCompliant.Should().BeTrue();
		result.Violations.Should().BeEmpty();
	}

	[Fact]
	public void Validate_With128CharacterVerifier_ReturnsCompliant()
	{
		// Arrange
		var verifier = new string('v', 128);

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		result.IsCompliant.Should().BeTrue();
		result.Violations.Should().BeEmpty();
	}

	[Fact]
	public void Validate_With129CharacterVerifier_ReturnsNonCompliant()
	{
		// Arrange
		var verifier = new string('v', 129);

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("between 43 and 128 characters"));
	}

	[Theory]
	[InlineData('-')]
	[InlineData('.')]
	[InlineData('_')]
	[InlineData('~')]
	public void Validate_With43CharacterVerifierContainingUnreservedSymbol_ReturnsCompliant(char symbol)
	{
		// Arrange
		var verifier = new string('v', 21) + symbol + new string('9', 21); // 21 + 1 + 21 = 43 chars

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		verifier.Length.Should().Be(43);
		result.IsCompliant.Should().BeTrue();
		result.Violations.Should().BeEmpty();
	}

	[Fact]
	public void Validate_With43CharacterVerifierContainingPlus_ReturnsNonCompliant()
	{
		// Arrange
		var verifier = new string('v', 42) + "+"; // 43 chars, '+' is not unreserved

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("unreserved characters"));
	}

	[Theory]
	[InlineData("")]
	[InlineData(null)]
	public void Validate_WithNullOrEmpty_ReturnsNonCompliant(string? value)
	{
		// Arrange
		var verifier = value!;

		// Act
		var result = CodeVerifierPolicy.Validate(verifier);

		// Assert
		result.IsCompliant.Should().BeFalse();
		result.Violations.Should().ContainSingle(violation =>
			violation.Contains("cannot be empty"));
	}
}
