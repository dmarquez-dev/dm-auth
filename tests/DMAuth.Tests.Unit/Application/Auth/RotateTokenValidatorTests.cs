using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.RotateToken;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class RotateTokenValidatorTests
{
	private readonly RotateTokenValidator _validator;

	public RotateTokenValidatorTests()
	{
		_validator = new RotateTokenValidator(new OAuthSettings());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void Validate_WithNullOrEmptyClientId_ReturnsSingleNotEmptyError(string? clientId)
	{
		// Arrange
		var command = new RotateTokenCommand(
			clientId!,
			"refresh_token_value",
			null);

		// Act
		var act = () =>
			_validator.Validate(command);

		// Assert
		var result = act.Should().NotThrow().Subject;
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(RotateTokenCommand.ClientId));
		error.ErrorCode.Should().Be("NotEmptyValidator");
		error.ErrorMessage.Should().Be("'Client Id' must not be empty.");
	}

	[Fact]
	public void Validate_WithClientIdLackingPrefix_ReturnsSinglePrefixError()
	{
		// Arrange
		var command = new RotateTokenCommand(
			"other_client",
			"refresh_token_value",
			null);

		// Act
		var result = _validator.Validate(command);

		// Assert
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(RotateTokenCommand.ClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}
}
