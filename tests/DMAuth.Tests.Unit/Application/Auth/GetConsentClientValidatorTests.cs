using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Auth.GetConsentClient;
using FluentAssertions;

namespace DMAuth.Tests.Unit.Application.Auth;

public class GetConsentClientValidatorTests
{
	private readonly GetConsentClientValidator _validator;

	public GetConsentClientValidatorTests()
	{
		_validator = new GetConsentClientValidator(new OAuthSettings());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void Validate_WithNullOrEmptyOAuthClientId_ReturnsSingleNotEmptyError(string? oauthClientId)
	{
		// Arrange
		var query = new GetConsentClientQuery(oauthClientId!);

		// Act
		var act = () =>
			_validator.Validate(query);

		// Assert
		var result = act.Should().NotThrow().Subject;
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(GetConsentClientQuery.OAuthClientId));
		error.ErrorCode.Should().Be("NotEmptyValidator");
	}

	[Fact]
	public void Validate_WithOAuthClientIdLackingPrefix_ReturnsSinglePrefixError()
	{
		// Arrange
		var query = new GetConsentClientQuery("other_client");

		// Act
		var result = _validator.Validate(query);

		// Assert
		var error = result.Errors.Should().ContainSingle().Subject;
		error.PropertyName.Should().Be(nameof(GetConsentClientQuery.OAuthClientId));
		error.ErrorMessage.Should().Be("client_id must begin with 'dmauth_'.");
	}
}
