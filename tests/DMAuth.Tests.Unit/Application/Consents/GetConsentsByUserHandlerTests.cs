using DMAuth.Application.Features.Consents.GetByUser;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Consents;

/// <summary>
///		Unit tests for <see cref="GetConsentsByUserHandler"/>.
/// </summary>
public class GetConsentsByUserHandlerTests
	: UnitTestBase
{
	private readonly IConsentRepository _consentRepository;
	private readonly IClientRepository _clientRepository;
	private readonly GetConsentsByUserHandler _handler;

	/// <summary>
	///		Creates the repository substitutes and the handler under test.
	/// </summary>
	public GetConsentsByUserHandlerTests()
	{
		_consentRepository = Substitute.For<IConsentRepository>();
		_clientRepository = Substitute.For<IClientRepository>();
		_handler = new GetConsentsByUserHandler(
			_consentRepository,
			_clientRepository);
	}

	/// <summary>
	///		Verifies that each consent is returned with its own client's name, its scopes split
	///		in stored order, and its grant time.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithConsents_ReturnsEachConsentWithItsOwnClientName()
	{
		// Arrange
		var userId = Guid.NewGuid();
		var alphaClient = CreateClient("Alpha Client");
		var betaClient = CreateClient("Beta Client");
		var alphaConsent = new Consent(
			userId,
			alphaClient.Id,
			"openid profile");
		var betaConsent = new Consent(
			userId,
			betaClient.Id,
			"openid");

		_consentRepository.FindByUserIdAsync(userId, Arg.Any<CancellationToken>())
			.Returns([alphaConsent, betaConsent]);
		_clientRepository.FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
			.Returns([betaClient, alphaClient]);

		var query = new GetConsentsByUserQuery(userId);

		// Act
		var result = await _handler.Handle(query, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().HaveCount(2);
		var alphaResponse = result.Value!.Single(response =>
			response.ConsentId == alphaConsent.Id);
		alphaResponse.ClientName.Should().Be("Alpha Client");
		alphaResponse.GrantedScopes.Should().Equal("openid", "profile");
		alphaResponse.GrantedAt.Should().Be(alphaConsent.GrantedAt);
		var betaResponse = result.Value!.Single(response =>
			response.ConsentId == betaConsent.Id);
		betaResponse.ClientName.Should().Be("Beta Client");
		betaResponse.GrantedScopes.Should().Equal("openid");
		betaResponse.GrantedAt.Should().Be(betaConsent.GrantedAt);
	}

	/// <summary>
	///		Verifies that a user with no consent receives a successful, empty list and that no
	///		client is looked up.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithNoConsents_ReturnsEmptyList()
	{
		// Arrange
		var userId = Guid.NewGuid();
		_consentRepository.FindByUserIdAsync(userId, Arg.Any<CancellationToken>())
			.Returns([]);
		_clientRepository.FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
			.Returns([]);

		var query = new GetConsentsByUserQuery(userId);

		// Act
		var result = await _handler.Handle(query, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().BeEmpty();
		await _clientRepository.DidNotReceive().FindByIdsAsync(
			Arg.Is<IReadOnlyCollection<Guid>>(ids =>
				ids.Count > 0),
			Arg.Any<CancellationToken>());
	}

	/// <summary>
	///		Verifies that a consent whose client is not returned by the client lookup is left
	///		out of the response.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenConsentClientMissing_OmitsThatConsent()
	{
		// Arrange
		var userId = Guid.NewGuid();
		var foundClient = CreateClient("Found Client");
		var foundConsent = new Consent(
			userId,
			foundClient.Id,
			"openid");
		var orphanConsent = new Consent(
			userId,
			Guid.NewGuid(),
			"openid");

		_consentRepository.FindByUserIdAsync(userId, Arg.Any<CancellationToken>())
			.Returns([foundConsent, orphanConsent]);
		_clientRepository.FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
			.Returns([foundClient]);

		var query = new GetConsentsByUserQuery(userId);

		// Act
		var result = await _handler.Handle(query, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().ContainSingle();
		result.Value!.Single().ConsentId.Should().Be(foundConsent.Id);
		result.Value!.Single().ClientName.Should().Be("Found Client");
	}

	private static Client CreateClient(string clientName) =>
		new(
			$"dma_{Guid.NewGuid():N}",
			clientName,
			ClientType.Public,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile"]);
}
