using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.RotateToken;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Entities.User;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Domain.ValueObjects;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Auth;

public class RotateTokenHandlerTests
	: UnitTestBase
{
	private readonly IClientRepository _clientRepository = Substitute.For<IClientRepository>();
	private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
	private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
	private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
	private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
	private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
	private readonly IConsentRepository _consentRepository = Substitute.For<IConsentRepository>();
	private readonly RotateTokenHandler _handler;
	private readonly Client _activeClient = CreateActiveClient();

	public RotateTokenHandlerTests()
	{
		_tokenService.GenerateAccessToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>())
			.Returns("access_token");

		_tokenService.GenerateRefreshToken()
			.Returns(("new_plain_refresh_token", "new_hashed_refresh_token"));

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(CreateUser());

		_consentRepository.FindByUserAndClientAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(callInfo =>
				new Consent(
					callInfo.ArgAt<Guid>(0),
					callInfo.ArgAt<Guid>(1),
					CoveringConsentScopes));

		_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>())
			.Returns(true);

		_handler = new RotateTokenHandler(
			_clientRepository,
			_refreshTokenRepository,
			_userRepository,
			_consentRepository,
			_tokenService,
			_passwordHasher,
			_unitOfWork);
	}

	[Fact]
	public async Task Handle_WhenClientNotFound_ReturnsInvalidClient()
	{
		// Arrange
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((Client?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
	}

	[Fact]
	public async Task Handle_WhenClientIsInactive_ReturnsInvalidClient()
	{
		// Arrange
		var client = CreateActiveClient();
		client.Deactivate();

		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(client);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
	}

	[Fact]
	public async Task Handle_WhenTokenNotFound_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((RefreshToken?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Refresh token is invalid.");
	}

	[Fact]
	public async Task Handle_WhenTokenAlreadyRevoked_RevokesTokenFamilyAndReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken();
		token.Revoke();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		await _refreshTokenRepository.Received(1).RevokeByTokenFamilyAsync(
			token.FamilyId,
			Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());

		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Refresh token has already been used.");
	}

	[Fact]
	public async Task Handle_WhenRotationLosesRace_RevokesTokenFamilyAndReturnsAlreadyUsed()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>())
			.Returns(false);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.Value.Should().BeNull();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Refresh token has already been used.");
		await _refreshTokenRepository.Received(1).RevokeByTokenFamilyAsync(
			token.FamilyId,
			Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).TrySaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
		Received.InOrder(() =>
		{
			_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>());
			_refreshTokenRepository.RevokeByTokenFamilyAsync(
				token.FamilyId,
				Arg.Any<CancellationToken>());
			_unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
		});
	}

	[Fact]
	public async Task Handle_WhenTokenClientIdMismatch_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken(clientId: Guid.NewGuid());

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Refresh token was issued to another client.");
	}

	[Fact]
	public async Task Handle_WhenTokenExpired_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken(expiresAt: DateTimeOffset.UtcNow.AddDays(-1));

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Refresh token has expired.");
	}

	[Fact]
	public async Task Handle_WithValidRequest_ReturnsSuccessWithNewTokens()
	{
		SetupActiveClient();
		SetupActiveRefreshToken();

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.AccessToken.Should().Be("access_token");
		result.Value.RefreshToken.Should().Be("new_plain_refresh_token");
	}

	[Fact]
	public async Task Handle_WithValidRequest_DoesNotReturnIdToken()
	{
		SetupActiveClient();
		SetupActiveRefreshToken();

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.Value!.IdToken.Should().BeNull();
	}

	[Fact]
	public async Task Handle_WithValidRequest_RotatesOldToken()
	{
		SetupActiveClient();

		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		await _handler.Handle(ValidCommand(), TestCancellationToken);

		token.RevokedAt.Should().NotBeNull();
		token.ReplacedByToken.Should().Be("new_hashed_refresh_token");
	}

	[Fact]
	public async Task Handle_WithValidRequest_AddsNewRefreshToken()
	{
		SetupActiveClient();
		SetupActiveRefreshToken();

		await _handler.Handle(ValidCommand(), TestCancellationToken);

		_refreshTokenRepository.Received(1).Add(Arg.Any<RefreshToken>());
	}

	[Fact]
	public async Task Handle_WithValidRequest_CommitsThroughTrySaveChanges()
	{
		// Arrange
		SetupActiveClient();
		SetupActiveRefreshToken();

		// Act
		await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		await _unitOfWork.Received(1).TrySaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenConfidentialClientSecretIsWrong_ReturnsInvalidClientWithoutLookingUpToken()
	{
		// Arrange
		var client = SetupConfidentialClient();
		SetupActiveRefreshToken(client.Id);

		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(false);

		var command = ValidCommand() with { ClientSecret = "wrong_secret" };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
		await _refreshTokenRepository.DidNotReceive().FindByTokenHashAsync(
			Arg.Any<string>(),
			Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public async Task Handle_WhenConfidentialClientSecretIsMissing_ReturnsInvalidClientWithoutLookingUpToken(
		string? clientSecret)
	{
		// Arrange
		var client = SetupConfidentialClient();
		SetupActiveRefreshToken(client.Id);

		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(true);

		var command = ValidCommand() with { ClientSecret = clientSecret };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
		await _refreshTokenRepository.DidNotReceive().FindByTokenHashAsync(
			Arg.Any<string>(),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenConfidentialClientSecretIsCorrect_ReturnsSuccess()
	{
		// Arrange
		var client = SetupConfidentialClient();
		SetupActiveRefreshToken(client.Id);

		_passwordHasher.Verify(
				ConfidentialSecret,
				Arg.Is<HashedPassword>(hashedPassword =>
					hashedPassword.Value == ConfidentialSecretHash))
			.Returns(true);

		var command = ValidCommand() with { ClientSecret = ConfidentialSecret };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_WhenPublicClientSendsNoSecret_ReturnsSuccessWithoutVerifyingSecret()
	{
		// Arrange
		SetupActiveClient();
		SetupActiveRefreshToken();

		var command = ValidCommand() with { ClientSecret = null };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_passwordHasher.DidNotReceive().Verify(
			Arg.Any<string>(),
			Arg.Any<HashedPassword>());
	}

	[Fact]
	public async Task Handle_WhenUserIsInactive_ReturnsInvalidGrantWithoutRotating()
	{
		// Arrange
		SetupActiveClient();
		SetupActiveRefreshToken();

		var user = CreateUser();
		user.Deactivate();

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(user);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(UserNotAvailableError);
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenUserNotFound_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();
		SetupActiveRefreshToken();

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns((User?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(UserNotAvailableError);
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenTokenCreatedBeforePasswordChange_ReturnsInvalidWithStampMessage()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		SpinWait.SpinUntil(
				() =>
					DateTimeOffset.UtcNow > token.CreatedAt,
				TimeSpan.FromSeconds(1))
			.Should().BeTrue();

		SetupUserWithChangedPassword();

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(IssuedBeforePasswordChangeError);
	}

	[Fact]
	public async Task Handle_WhenTokenCreatedBeforePasswordChange_DoesNotRevokeFamilyRotateOrSave()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		SpinWait.SpinUntil(
				() =>
					DateTimeOffset.UtcNow > token.CreatedAt,
				TimeSpan.FromSeconds(1))
			.Should().BeTrue();

		SetupUserWithChangedPassword();

		// Act
		await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
		token.RevokedAt.Should().BeNull();
		token.ReplacedByToken.Should().BeNull();
	}

	[Fact]
	public async Task Handle_WhenTokenCreatedAfterPasswordChange_ReturnsSuccess()
	{
		// Arrange
		SetupActiveClient();

		var user = SetupUserWithChangedPassword();

		SpinWait.SpinUntil(
				() =>
					DateTimeOffset.UtcNow > user.PasswordChangedAt!.Value,
				TimeSpan.FromSeconds(1))
			.Should().BeTrue();

		SetupActiveRefreshToken();

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_WhenUserPasswordNeverChanged_ReturnsSuccess()
	{
		// Arrange
		SetupActiveClient();
		SetupActiveRefreshToken();

		var user = CreateUser();

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(user);

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		user.PasswordChangedAt.Should().BeNull();
		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_WhenUserHoldsNoConsentForClient_ReturnsInvalidWithoutRotatingOrSaving()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		_consentRepository.FindByUserAndClientAsync(token.UserId, _activeClient.Id, Arg.Any<CancellationToken>())
			.Returns((Consent?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(ConsentNoLongerCoversTokenError);
		token.RevokedAt.Should().BeNull();
		token.ReplacedByToken.Should().BeNull();
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenConsentLacksOneOfTokenScopes_ReturnsInvalidWithoutRotatingOrSaving()
	{
		// Arrange
		SetupActiveClient();

		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		_consentRepository.FindByUserAndClientAsync(token.UserId, _activeClient.Id, Arg.Any<CancellationToken>())
			.Returns(new Consent(
				token.UserId,
				_activeClient.Id,
				"OpenID offline_access"));

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(ConsentNoLongerCoversTokenError);
		token.RevokedAt.Should().BeNull();
		token.ReplacedByToken.Should().BeNull();
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	private User SetupUserWithChangedPassword()
	{
		var user = CreateUser();
		user.ChangePassword(new HashedPassword("$2a$12$examplenewhashedpasswordvalue"));

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(user);

		return user;
	}

	private Client SetupConfidentialClient()
	{
		var client = new Client(
			"dmauth_test_client",
			"Test Client",
			ClientType.Confidential,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile", "offline_access"],
			ConfidentialSecretHash);

		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(client);

		return client;
	}

	private void SetupActiveClient()
	{
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(_activeClient);
	}

	private void SetupActiveRefreshToken(Guid? clientId = null)
	{
		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(CreateActiveRefreshToken(clientId));
	}

	private static Client CreateActiveClient() =>
		new(
			"dmauth_test_client",
			"Test Client",
			ClientType.Public,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile", "offline_access"]);

	private RefreshToken CreateActiveRefreshToken(
		Guid? clientId = null,
		DateTimeOffset? expiresAt = null) =>
		new(
			HashValue(PlainToken),
			Guid.NewGuid(),
			clientId ?? _activeClient.Id,
			expiresAt ?? DateTimeOffset.UtcNow.AddDays(30),
			"openid profile",
			Guid.NewGuid());

	private static User CreateUser() =>
		new(
			new Email("user@example.com"),
			"testuser",
			new HashedPassword("$2a$12$examplehashedpasswordvalue"),
			"Test User");

	private static RotateTokenCommand ValidCommand() =>
		new(
			"dmauth_test_client",
			PlainToken,
			null);

	private static string HashValue(string value) =>
		Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

	private const string PlainToken = "test_plain_refresh_token";
	private const string UserNotAvailableError = "The user this refresh token was issued to is not available.";
	private const string IssuedBeforePasswordChangeError = "Refresh token was issued before the user's password changed.";
	private const string ConsentNoLongerCoversTokenError = "The user's consent for this client no longer covers this refresh token.";
	private const string CoveringConsentScopes = "openid profile offline_access";
	private const string ConfidentialSecret = "correct_client_secret";
	private const string ConfidentialSecretHash = "$2a$12$exampleclientsecrethashvalue";
}
