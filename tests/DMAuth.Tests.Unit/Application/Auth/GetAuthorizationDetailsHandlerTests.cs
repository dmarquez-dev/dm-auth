using DMAuth.Application.Features.Auth.GetAuthorizationDetails;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Auth;

public class GetAuthorizationDetailsHandlerTests
	: UnitTestBase
{
	private readonly IClientRepository _clientRepository = Substitute.For<IClientRepository>();
	private readonly IConsentRepository _consentRepository = Substitute.For<IConsentRepository>();
	private readonly GetAuthorizationDetailsHandler _handler;

	public GetAuthorizationDetailsHandlerTests()
	{
		_handler = new GetAuthorizationDetailsHandler(
			_clientRepository,
			_consentRepository);
	}

	[Fact]
	public async Task Handle_WhenConsentHoldsScopeInDifferentCase_ReturnsConsentNotRequired()
	{
		// Arrange
		SetupActiveClient();

		_consentRepository.FindByUserAndClientAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(new Consent(Guid.NewGuid(), Guid.NewGuid(), "OpenID"));

		var query = new GetAuthorizationDetailsQuery(
			Guid.NewGuid(),
			"dmauth_test_client",
			["openid"]);

		// Act
		var result = await _handler.Handle(query, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value!.IsConsentRequired.Should().BeFalse();
	}

	[Fact]
	public async Task Handle_WhenConsentLacksRequestedScope_ReturnsConsentRequired()
	{
		// Arrange
		SetupActiveClient();

		_consentRepository.FindByUserAndClientAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(new Consent(Guid.NewGuid(), Guid.NewGuid(), "openid"));

		var query = new GetAuthorizationDetailsQuery(
			Guid.NewGuid(),
			"dmauth_test_client",
			["openid", "profile"]);

		// Act
		var result = await _handler.Handle(query, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value!.IsConsentRequired.Should().BeTrue();
	}

	private void SetupActiveClient()
	{
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(new Client(
				"dmauth_test_client",
				"Test Client",
				ClientType.Public,
				Guid.NewGuid(),
				["https://example.com/callback"],
				["openid", "profile"]));
	}
}
