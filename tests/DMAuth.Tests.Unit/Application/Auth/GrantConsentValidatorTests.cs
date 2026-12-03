using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.GrantConsent;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class GrantConsentValidatorTests
{
	private readonly GrantConsentValidator _validator;

	public GrantConsentValidatorTests()
	{
		_validator = new GrantConsentValidator(new OAuthSettings());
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
		error.PropertyName.Should().Be(nameof(GrantConsentCommand.OAuthClientId));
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
		error.PropertyName.Should().Be(nameof(GrantConsentCommand.OAuthClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}

	private static GrantConsentCommand ValidCommand() =>
		new(
			Guid.Parse("8f14e45f-ceea-467a-9575-6a2b1c3d4e5f"),
			"dmauth_client",
			["openid"],
			"https://example.com/callback",
			"state",
			"challenge",
			"S256");
}
