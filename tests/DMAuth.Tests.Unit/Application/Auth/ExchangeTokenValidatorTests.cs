using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.ExchangeToken;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class ExchangeTokenValidatorTests
{
	private readonly ExchangeTokenValidator _validator;

	public ExchangeTokenValidatorTests()
	{
		_validator = new ExchangeTokenValidator(new OAuthSettings());
	}

	[Fact]
	public void Validate_With42CharacterCodeVerifier_ReturnsCodeVerifierError()
	{
		// Arrange
		var command = ValidCommand() with { CodeVerifier = new string('v', 42) };

		// Act
		var result = _validator.Validate(command);

		// Assert
		result.IsValid.Should().BeFalse();
		result.Errors.Should().Contain(error =>
			error.PropertyName == nameof(ExchangeTokenCommand.CodeVerifier));
	}

	[Fact]
	public void Validate_With43CharacterCodeVerifierAndValidFields_ReturnsNoErrors()
	{
		// Arrange
		var command = ValidCommand();

		// Act
		var result = _validator.Validate(command);

		// Assert
		command.CodeVerifier.Length.Should().Be(43);
		result.IsValid.Should().BeTrue();
		result.Errors.Should().BeEmpty();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void Validate_WithNullOrEmptyClientId_ReturnsSingleNotEmptyError(string? clientId)
	{
		// Arrange
		var command = ValidCommand() with { ClientId = clientId! };

		// Act
		var act = () =>
			_validator.Validate(command);

		// Assert
		var result = act.Should().NotThrow().Subject;
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(ExchangeTokenCommand.ClientId));
		error.ErrorCode.Should().Be("NotEmptyValidator");
	}

	[Fact]
	public void Validate_WithClientIdLackingPrefix_ReturnsSinglePrefixError()
	{
		// Arrange
		var command = ValidCommand() with { ClientId = "other_client" };

		// Act
		var result = _validator.Validate(command);

		// Assert
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(ExchangeTokenCommand.ClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}

	private static ExchangeTokenCommand ValidCommand() =>
		new(
			"authorization_code",
			"plain_code",
			"dmauth_client",
			"https://example.com/callback",
			new string('v', 43),
			null);
}
