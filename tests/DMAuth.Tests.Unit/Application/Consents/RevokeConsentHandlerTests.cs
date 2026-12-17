using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Consents.Revoke;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Interfaces;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Consents;

/// <summary>
///		Unit tests for <see cref="RevokeConsentHandler"/>.
/// </summary>
public class RevokeConsentHandlerTests
	: UnitTestBase
{
	private readonly IConsentRepository _consentRepository;
	private readonly IRefreshTokenRepository _refreshTokenRepository;
	private readonly IAuthorizationCodeRepository _authorizationCodeRepository;
	private readonly IUnitOfWork _unitOfWork;
	private readonly RevokeConsentHandler _handler;

	/// <summary>
	///		Creates the repository and unit-of-work substitutes and the handler under test.
	/// </summary>
	public RevokeConsentHandlerTests()
	{
		_consentRepository = Substitute.For<IConsentRepository>();
		_refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
		_authorizationCodeRepository = Substitute.For<IAuthorizationCodeRepository>();
		_unitOfWork = Substitute.For<IUnitOfWork>();
		_handler = new RevokeConsentHandler(
			_consentRepository,
			_refreshTokenRepository,
			_authorizationCodeRepository,
			_unitOfWork);
	}

	/// <summary>
	///		Verifies that a consent of another user is answered as not found and that nothing
	///		is removed, revoked or saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenConsentBelongsToAnotherUser_ReturnsNotFoundWithoutSaving()
	{
		// Arrange
		var consent = new Consent(
			Guid.NewGuid(),
			Guid.NewGuid(),
			"openid");
		_consentRepository.FindByIdAsync(consent.Id, Arg.Any<CancellationToken>())
			.Returns(consent);

		var command = new RevokeConsentCommand(consent.Id, Guid.NewGuid());

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
		result.Error.Should().Be("Consent not found.");
		await AssertNothingStagedOrSavedAsync();
	}

	/// <summary>
	///		Verifies that an absent consent is answered as not found and that nothing is
	///		removed, revoked or saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenConsentNotFound_ReturnsNotFoundWithoutSaving()
	{
		// Arrange
		_consentRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns((Consent?)null);

		var command = new RevokeConsentCommand(Guid.NewGuid(), Guid.NewGuid());

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
		result.Error.Should().Be("Consent not found.");
		await AssertNothingStagedOrSavedAsync();
	}

	/// <summary>
	///		Verifies that an owned consent is removed, that the user's refresh tokens and unused
	///		authorization codes for the consented client are revoked, and that all of it is
	///		staged before one single save.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithOwnedConsent_RemovesConsentRevokesThatClientsGrantsAndSavesOnce()
	{
		// Arrange
		var userId = Guid.NewGuid();
		var consent = new Consent(
			userId,
			Guid.NewGuid(),
			"openid");
		_consentRepository.FindByIdAsync(consent.Id, Arg.Any<CancellationToken>())
			.Returns(consent);

		var command = new RevokeConsentCommand(consent.Id, userId);

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_consentRepository.Received(1).Remove(consent);
		await _refreshTokenRepository.Received(1).RevokeByUserAndClientAsync(
			userId,
			consent.ClientId,
			Arg.Any<CancellationToken>());
		await _authorizationCodeRepository.Received(1).RevokeUnusedByUserAndClientAsync(
			userId,
			consent.ClientId,
			Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
		Received.InOrder(() =>
		{
			_consentRepository.Remove(consent);
			_refreshTokenRepository.RevokeByUserAndClientAsync(
				userId,
				consent.ClientId,
				Arg.Any<CancellationToken>());
			_authorizationCodeRepository.RevokeUnusedByUserAndClientAsync(
				userId,
				consent.ClientId,
				Arg.Any<CancellationToken>());
			_unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
		});
	}

	private async Task AssertNothingStagedOrSavedAsync()
	{
		_consentRepository.DidNotReceive().Remove(Arg.Any<Consent>());
		await _refreshTokenRepository.DidNotReceive().RevokeByUserAndClientAsync(
			Arg.Any<Guid>(),
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _authorizationCodeRepository.DidNotReceive().RevokeUnusedByUserAndClientAsync(
			Arg.Any<Guid>(),
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}
}
