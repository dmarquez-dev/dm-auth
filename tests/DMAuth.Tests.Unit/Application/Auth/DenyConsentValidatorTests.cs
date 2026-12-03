using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.DenyConsent;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class DenyConsentValidatorTests
{
	private readonly DenyConsentValidator _validator;

	public DenyConsentValidatorTests()
	{
		_validator = new DenyConsentValidator(new OAuthSettings());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void Validate_WithNullOrEmptyOAuthClientId_ReturnsSingleNotEmptyError(string? oauthClientId)
	{
		// Arrange
		var command = ValidCommand() with { OAuthClientId = oauthClientId! };

		// Act
		var act = () =>
			_validator.Validate(command);

		// Assert
		var result = act.Should().NotThrow().Subject;
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(DenyConsentCommand.OAuthClientId));
		error.ErrorCode.Should().Be("NotEmptyValidator");
	}

	[Fact]
	public void Validate_WithOAuthClientIdLackingPrefix_ReturnsSinglePrefixError()
	{
		// Arrange
		var command = ValidCommand() with { OAuthClientId = "other_client" };

		// Act
		var result = _validator.Validate(command);

		// Assert
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(DenyConsentCommand.OAuthClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}

	private static DenyConsentCommand ValidCommand() =>
		new(
			"dmauth_client",
			"https://example.com/callback",
			"state");
}
