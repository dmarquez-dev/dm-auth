using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.GetConsentClient;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Auth;

public class GetConsentClientHandlerTests
	: UnitTestBase
{
	private const string OAuthClientId = "dmauth_consent_client";
	private const string ClientName = "Consent Display Name";

	private readonly IClientRepository _clientRepository = Substitute.For<IClientRepository>();
	private readonly GetConsentClientHandler _handler;

	public GetConsentClientHandlerTests()
	{
		_handler = new GetConsentClientHandler(
			_clientRepository);
	}

	[Fact]
	public async Task Handle_WhenClientExists_ReturnsClientName()
	{
		// Arrange
		_clientRepository.FindByClientIdAsync(OAuthClientId, Arg.Any<CancellationToken>())
			.Returns(CreateActiveClient());

		// Act
		var result = await _handler.Handle(new GetConsentClientQuery(OAuthClientId), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value!.ClientName.Should().Be(ClientName);
	}

	[Fact]
	public async Task Handle_WhenClientNotFound_ReturnsNotFound()
	{
		// Arrange
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((Client?)null);

		// Act
		var result = await _handler.Handle(new GetConsentClientQuery(OAuthClientId), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
	}

	[Fact]
	public async Task Handle_WhenClientIsInactive_ReturnsNotFound()
	{
		// Arrange
		var client = CreateActiveClient();
		client.Deactivate();

		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(client);

		// Act
		var result = await _handler.Handle(new GetConsentClientQuery(OAuthClientId), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
	}

	private static Client CreateActiveClient() =>
		new(
			OAuthClientId,
			ClientName,
			ClientType.Public,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid"]);
}
