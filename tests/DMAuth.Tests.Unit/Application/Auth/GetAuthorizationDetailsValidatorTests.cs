using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.GetAuthorizationDetails;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class GetAuthorizationDetailsValidatorTests
{
	private readonly GetAuthorizationDetailsValidator _validator;

	public GetAuthorizationDetailsValidatorTests()
	{
		_validator = new GetAuthorizationDetailsValidator(new OAuthSettings());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void Validate_WithNullOrEmptyOAuthClientId_ReturnsSingleNotEmptyError(string? oauthClientId)
	{
		// Arrange
		var query = ValidQuery() with { OAuthClientId = oauthClientId! };

		// Act
		var act = () =>
			_validator.Validate(query);

		// Assert
		var result = act.Should().NotThrow().Subject;
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(GetAuthorizationDetailsQuery.OAuthClientId));
		error.ErrorCode.Should().Be("NotEmptyValidator");
	}

	[Fact]
	public void Validate_WithOAuthClientIdLackingPrefix_ReturnsSinglePrefixError()
	{
		// Arrange
		var query = ValidQuery() with { OAuthClientId = "other_client" };

		// Act
		var result = _validator.Validate(query);

		// Assert
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(GetAuthorizationDetailsQuery.OAuthClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}

	private static GetAuthorizationDetailsQuery ValidQuery() =>
		new(
			Guid.Parse("8f14e45f-ceea-467a-9575-6a2b1c3d4e5f"),
			"dmauth_client",
			["openid"]);
}
