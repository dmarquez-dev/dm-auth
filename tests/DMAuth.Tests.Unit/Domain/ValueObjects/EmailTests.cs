using DMAuth.Domain.Exceptions;
using DMAuth.Domain.ValueObjects;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Domain.ValueObjects;

public class EmailTests
{
	[Fact]
	public void Constructor_WithValidEmail_StoresLowercaseValue()
	{
		var email = new Email("User@Example.com");

		email.Value.Should().Be("user@example.com");
	}

	[Fact]
	public void Constructor_WithAlreadyLowercaseEmail_StoresValue()
	{
		var email = new Email("user@example.com");

		email.Value.Should().Be("user@example.com");
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void Constructor_WithEmptyOrWhitespace_ThrowsDomainException(string value)
	{
		var act = () => new Email(value);

		act.Should().Throw<DomainException>()
			.WithMessage("Email cannot be empty.");
	}

	[Fact]
	public void Constructor_WithNoAtSign_ThrowsDomainException()
	{
		var act = () => new Email("invalidemail.com");

		act.Should().Throw<DomainException>()
			.WithMessage("Email format is invalid.");
	}

	[Fact]
	public void Constructor_WithEmailExceeding256Chars_ThrowsDomainException()
	{
		var longEmail = new string('a', 251) + "@b.com"; // 257 chars

		var act = () => new Email(longEmail);

		act.Should().Throw<DomainException>()
			.WithMessage("*must not exceed 256 characters*");
	}

	[Fact]
	public void TwoEmails_WithSameValue_AreEqual()
	{
		var first = new Email("user@example.com");
		var second = new Email("user@example.com");

		first.Should().Be(second);
	}

	[Fact]
	public void TwoEmails_WithSameValueDifferentCase_AreEqual()
	{
		var first = new Email("User@Example.com");
		var second = new Email("user@example.com");

		first.Should().Be(second);
	}

	[Fact]
	public void TwoEmails_WithDifferentValues_AreNotEqual()
	{
		var first = new Email("user@example.com");
		var second = new Email("other@example.com");

		first.Should().NotBe(second);
	}

	[Fact]
	public void Constructor_WithSurroundingWhitespaceAndMixedCase_StoresTrimmedLowercaseValue()
	{
		// Arrange
		const string value = "  User@Example.com ";

		// Act
		var email = new Email(value);

		// Assert
		email.Value.Should().Be("user@example.com");
	}

	[Fact]
	public void Constructor_WithZeroWidthSpace_ThrowsDomainException()
	{
		// Arrange
		const string value = "user​@example.com";

		// Act
		var act = () => new Email(value);

		// Assert
		act.Should().Throw<DomainException>()
			.WithMessage("Email must contain only printable ASCII characters.");
	}

	[Theory]
	[InlineData("user@example.com")]
	[InlineData("User@Example.com")]
	[InlineData("  User@Example.com ")]
	public void TryCreate_WithValidEmail_ReturnsTrueAndConstructorValue(string value)
	{
		// Arrange
		var expectedValue = new Email(value).Value;

		// Act
		var created = Email.TryCreate(value, out var email);

		// Assert
		created.Should().BeTrue();
		email.Should().NotBeNull();
		email!.Value.Should().Be(expectedValue);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("invalidemail.com")]
	[InlineData("user​@example.com")]
	public void TryCreate_WithInvalidEmail_ReturnsFalseWithoutThrowing(string? value)
	{
		// Arrange
		var created = true;
		Email? email = new Email("sentinel@example.com");

		// Act
		var act = () =>
		{
			created = Email.TryCreate(value, out email);
		};

		// Assert
		act.Should().NotThrow();
		created.Should().BeFalse();
		email.Should().BeNull();
	}

	[Fact]
	public void Rehydrate_WithStoredValueOutsidePrintableAscii_ReturnsEmailWithThatValue()
	{
		// Arrange
		const string storedValue = "usér@example.com";

		// Act
		var email = Email.Rehydrate(storedValue);

		// Assert
		email.Value.Should().Be("usér@example.com");
	}

	[Fact]
	public void Rehydrate_WithSurroundingWhitespaceAndMixedCase_KeepsValueExactly()
	{
		// Arrange
		const string storedValue = "  User@Example.com ";

		// Act
		var email = Email.Rehydrate(storedValue);

		// Assert
		email.Value.Should().Be("  User@Example.com ");
	}

	[Fact]
	public void Rehydrate_WithNull_ThrowsArgumentNullException()
	{
		// Arrange
		string storedValue = null!;

		// Act
		var act = () => Email.Rehydrate(storedValue);

		// Assert
		act.Should().Throw<ArgumentNullException>();
	}
}
