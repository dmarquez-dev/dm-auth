using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.Authorize;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class AuthorizeValidatorTests
{
	private readonly AuthorizeValidator _validator;

	public AuthorizeValidatorTests()
	{
		_validator = new AuthorizeValidator(new OAuthSettings());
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
		error.PropertyName.Should().Be(nameof(AuthorizeCommand.ClientId));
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
		error.PropertyName.Should().Be(nameof(AuthorizeCommand.ClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}

	private static AuthorizeCommand ValidCommand() =>
		new(
			"dmauth_client",
			"https://example.com/callback",
			"code",
			"openid",
			"state",
			"challenge",
			"S256");
}
