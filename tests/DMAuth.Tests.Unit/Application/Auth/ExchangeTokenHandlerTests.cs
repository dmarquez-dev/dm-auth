using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.ExchangeToken;
using DMAuth.Domain.Entities.AuthorizationCode;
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

public class ExchangeTokenHandlerTests
	: UnitTestBase
{
	private readonly IClientRepository _clientRepository = Substitute.For<IClientRepository>();
	private readonly IAuthorizationCodeRepository _authCodeRepository = Substitute.For<IAuthorizationCodeRepository>();
	private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
	private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
	private readonly IConsentRepository _consentRepository = Substitute.For<IConsentRepository>();
	private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
	private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
	private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
	private readonly ExchangeTokenHandler _handler;
	private readonly Client _activeClient = CreateActiveClient();

	public ExchangeTokenHandlerTests()
	{
		_tokenService.GenerateAccessToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>())
			.Returns("access_token");

		_tokenService.GenerateRefreshToken()
			.Returns(("plain_refresh_token", "hashed_refresh_token"));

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

		_handler = new ExchangeTokenHandler(
			_clientRepository,
			_authCodeRepository,
			_refreshTokenRepository,
			_userRepository,
			_consentRepository,
			_tokenService,
			_passwordHasher,
			_unitOfWork);
	}

	[Fact]
	public async Task Handle_WhenGrantTypeIsNotAuthorizationCode_ReturnsInvalid()
	{
		var command = ValidCommand() with { GrantType = "implicit" };

		var result = await _handler.Handle(command, TestCancellationToken);

		result.ErrorType.Should().Be(ResultError.Invalid);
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
	public async Task Handle_WhenCodeNotFound_ReturnsInvalid()
	{
		// Arrange
		SetupActiveClient();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((AuthorizationCode?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code is invalid.");
	}

	[Fact]
	public async Task Handle_WhenCodeClientIdMismatch_ReturnsInvalid()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode(clientId: Guid.NewGuid());

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code was issued to another client.");
	}

	[Fact]
	public async Task Handle_WhenRedirectUriMismatch_ReturnsInvalid()
	{
		SetupActiveClient();

		var authCode = CreateAuthCode(redirectUri: "https://other.example.com/callback");

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.ErrorType.Should().Be(ResultError.Invalid);
	}

	[Fact]
	public async Task Handle_WhenCodeExpired_ReturnsInvalid()
	{
		SetupActiveClient();

		var authCode = CreateAuthCode(expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1));

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.ErrorType.Should().Be(ResultError.Invalid);
	}

	[Fact]
	public async Task Handle_WhenCodeAlreadyUsed_RevokesTokenFamilyAndReturnsInvalid()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode();
		authCode.MarkAsUsed();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		await _refreshTokenRepository.Received(1).RevokeByTokenFamilyAsync(
			authCode.Id,
			Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());

		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code has already been used.");
	}

	[Fact]
	public async Task Handle_WhenExchangeLosesRace_RevokesTokenFamilyAndReturnsAlreadyUsed()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode(scopes: "openid offline_access");

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>())
			.Returns(false);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.Value.Should().BeNull();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code has already been used.");
		await _refreshTokenRepository.Received(1).RevokeByTokenFamilyAsync(
			authCode.Id,
			Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).TrySaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
		Received.InOrder(() =>
		{
			_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>());
			_refreshTokenRepository.RevokeByTokenFamilyAsync(
				authCode.Id,
				Arg.Any<CancellationToken>());
			_unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
		});
	}

	[Fact]
	public async Task Handle_WhenCodeRevoked_ReturnsInvalidWithRevokedMessage()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode();
		authCode.Revoke();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code has been revoked.");
	}

	[Fact]
	public async Task Handle_WhenCodeRevoked_DoesNotRevokeTokenFamilyOrSave()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode();
		authCode.Revoke();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		// Act
		await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenCodeUsedAndRevoked_RevokesTokenFamilyAndReturnsAlreadyUsed()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode();
		authCode.MarkAsUsed();
		authCode.Revoke();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		await _refreshTokenRepository.Received(1).RevokeByTokenFamilyAsync(
			authCode.Id,
			Arg.Any<CancellationToken>());
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code has already been used.");
	}

	[Fact]
	public async Task Handle_WhenCodeExpiredAndRevoked_ReturnsExpired()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode(expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1));
		authCode.Revoke();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Authorization code has expired.");
	}

	[Fact]
	public async Task Handle_WhenCodeVerifierMismatch_ReturnsInvalid()
	{
		SetupActiveClient();

		var authCode = CreateAuthCode();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		var command = ValidCommand() with { CodeVerifier = new string('B', 43) };

		var result = await _handler.Handle(command, TestCancellationToken);

		result.ErrorType.Should().Be(ResultError.Invalid);
	}

	[Fact]
	public async Task Handle_WithValidRequest_ReturnsSuccessWithAccessToken()
	{
		SetupActiveClient();
		SetupValidAuthCode();

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.AccessToken.Should().Be("access_token");
	}

	[Fact]
	public async Task Handle_WhenOpenIdScopeGranted_ReturnsIdToken()
	{
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid profile");
		SetupUser();

		_tokenService.GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>())
			.Returns("id_token");

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.IdToken.Should().Be("id_token");
	}

	[Fact]
	public async Task Handle_WhenOpenIdScopeGranted_AndUserNotFound_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid");

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns((User?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(UserNotAvailableError);
	}

	[Fact]
	public async Task Handle_WhenOfflineAccessScopeGranted_AddsRefreshTokenAndReturnsIt()
	{
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid offline_access");
		SetupUser();

		_tokenService.GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>())
			.Returns("id_token");

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.RefreshToken.Should().Be("plain_refresh_token");
		_refreshTokenRepository.Received(1).Add(Arg.Any<RefreshToken>());
	}

	[Fact]
	public async Task Handle_WhenOfflineAccessScopeNotGranted_DoesNotAddRefreshToken()
	{
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid profile");
		SetupUser();

		_tokenService.GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>())
			.Returns("id_token");

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.Value!.RefreshToken.Should().BeNull();
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
	}

	[Fact]
	public async Task Handle_WithValidRequest_CommitsThroughTrySaveChanges()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode();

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
	public async Task Handle_WhenConfidentialClientSecretIsWrong_ReturnsInvalidClientWithoutLookingUpCode()
	{
		// Arrange
		var client = SetupConfidentialClient(ConfidentialSecretHash);
		SetupValidAuthCode(clientId: client.Id);

		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(false);

		var command = ValidCommand() with { ClientSecret = "wrong_secret" };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
		await _authCodeRepository.DidNotReceive().FindByCodeHashAsync(
			Arg.Any<string>(),
			Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public async Task Handle_WhenConfidentialClientSecretIsMissing_ReturnsInvalidClientWithoutLookingUpCode(
		string? clientSecret)
	{
		// Arrange
		var client = SetupConfidentialClient(ConfidentialSecretHash);
		SetupValidAuthCode(clientId: client.Id);

		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(true);

		var command = ValidCommand() with { ClientSecret = clientSecret };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
		await _authCodeRepository.DidNotReceive().FindByCodeHashAsync(
			Arg.Any<string>(),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenConfidentialClientHasNoSecretHash_ReturnsInvalidClientWithoutThrowing()
	{
		// Arrange
		var client = SetupConfidentialClient(clientSecretHash: null);
		SetupValidAuthCode(clientId: client.Id);

		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(true);

		var command = ValidCommand() with { ClientSecret = ConfidentialSecret };

		// Act
		var act = () =>
			_handler.Handle(command, TestCancellationToken);

		// Assert
		var result = (await act.Should().NotThrowAsync()).Subject;
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
	}

	[Fact]
	public async Task Handle_WhenConfidentialClientSecretIsCorrect_ReturnsSuccess()
	{
		// Arrange
		var client = SetupConfidentialClient(ConfidentialSecretHash);
		SetupValidAuthCode(clientId: client.Id);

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
		SetupValidAuthCode();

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
	public async Task Handle_WhenUserIsInactiveWithoutOpenIdScope_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "profile offline_access");
		SetupInactiveUser();

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(UserNotAvailableError);
		_tokenService.DidNotReceive().GenerateAccessToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<string>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenUserIsInactiveWithOpenIdScope_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid profile");
		SetupInactiveUser();

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(UserNotAvailableError);
		_tokenService.DidNotReceive().GenerateAccessToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<string>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenUserNotFoundWithoutOpenIdScope_ReturnsInvalidGrant()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "profile");

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns((User?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(UserNotAvailableError);
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenCodeCreatedBeforePasswordChange_ReturnsInvalidWithStampMessage()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode();

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		SpinWait.SpinUntil(
				() =>
					DateTimeOffset.UtcNow > authCode.CreatedAt,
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
	public async Task Handle_WhenCodeCreatedBeforePasswordChange_DoesNotMarkUsedRevokeFamilyOrSave()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode(scopes: "openid offline_access");

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		SpinWait.SpinUntil(
				() =>
					DateTimeOffset.UtcNow > authCode.CreatedAt,
				TimeSpan.FromSeconds(1))
			.Should().BeTrue();

		SetupUserWithChangedPassword();

		// Act
		await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		authCode.UsedAt.Should().BeNull();
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenCodeCreatedAfterPasswordChange_ReturnsSuccess()
	{
		// Arrange
		SetupActiveClient();

		var user = SetupUserWithChangedPassword();

		SpinWait.SpinUntil(
				() =>
					DateTimeOffset.UtcNow > user.PasswordChangedAt!.Value,
				TimeSpan.FromSeconds(1))
			.Should().BeTrue();

		SetupValidAuthCode();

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
		SetupValidAuthCode();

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
	public async Task Handle_WhenUserHoldsNoConsentForClient_ReturnsInvalidWithoutMarkingUsedOrSaving()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode(scopes: "openid offline_access");

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		_consentRepository.FindByUserAndClientAsync(authCode.UserId, _activeClient.Id, Arg.Any<CancellationToken>())
			.Returns((Consent?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(ConsentNoLongerCoversCodeError);
		authCode.UsedAt.Should().BeNull();
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenConsentLacksOneOfCodeScopes_ReturnsInvalidWithoutMarkingUsedOrSaving()
	{
		// Arrange
		SetupActiveClient();

		var authCode = CreateAuthCode(scopes: "openid offline_access");

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);

		_consentRepository.FindByUserAndClientAsync(authCode.UserId, _activeClient.Id, Arg.Any<CancellationToken>())
			.Returns(new Consent(
				authCode.UserId,
				_activeClient.Id,
				"OpenID profile"));

		// Act
		var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be(ConsentNoLongerCoversCodeError);
		authCode.UsedAt.Should().BeNull();
		_refreshTokenRepository.DidNotReceive().Add(Arg.Any<RefreshToken>());
		await _refreshTokenRepository.DidNotReceive().RevokeByTokenFamilyAsync(
			Arg.Any<Guid>(),
			Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenOpenIdScopeGrantedInDifferentCase_GeneratesIdToken()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "OpenID");
		SetupUser();

		_tokenService.GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>())
			.Returns("id_token");

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		_tokenService.Received(1).GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>());
		result.IsSuccess.Should().BeTrue();
		result.Value!.IdToken.Should().NotBeNull();
	}

	[Fact]
	public async Task Handle_WhenProfileAndEmailScopesGrantedInDifferentCase_PassesNameAndEmailToIdToken()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid Profile Email");
		SetupUser();

		_tokenService.GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>())
			.Returns("id_token");

		// Act
		await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		_tokenService.Received(1).GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			"Test User",
			"user@example.com",
			Arg.Any<bool?>());
	}

	[Fact]
	public async Task Handle_WhenOfflineAccessScopeGrantedInDifferentCase_AddsRefreshTokenAndReturnsIt()
	{
		// Arrange
		SetupActiveClient();
		SetupValidAuthCode(scopes: "openid Offline_Access");
		SetupUser();

		_tokenService.GenerateIdToken(
			Arg.Any<Guid>(),
			Arg.Any<string>(),
			Arg.Any<DateTimeOffset>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<string?>(),
			Arg.Any<bool?>())
			.Returns("id_token");

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value!.RefreshToken.Should().Be("plain_refresh_token");
		_refreshTokenRepository.Received(1).Add(Arg.Any<RefreshToken>());
	}

	private void SetupInactiveUser()
	{
		var user = CreateUser();
		user.Deactivate();

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(user);
	}

	private Client SetupConfidentialClient(string? clientSecretHash)
	{
		var client = new Client(
			"dmauth_test_client",
			"Test Client",
			ClientType.Confidential,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile", "email", "offline_access"],
			clientSecretHash);

		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(client);

		return client;
	}

	private void SetupActiveClient()
	{
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(_activeClient);
	}

	private void SetupValidAuthCode(
		string scopes = "profile",
		Guid? clientId = null)
	{
		var authCode = CreateAuthCode(
			clientId: clientId,
			scopes: scopes);

		_authCodeRepository.FindByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(authCode);
	}

	private void SetupUser()
	{
		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(CreateUser());
	}

	private User SetupUserWithChangedPassword()
	{
		var user = CreateUser();
		user.ChangePassword(new HashedPassword("$2a$12$examplenewhashedpasswordvalue"));

		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(user);

		return user;
	}

	private static Client CreateActiveClient() =>
		new(
			"dmauth_test_client",
			"Test Client",
			ClientType.Public,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile", "email", "offline_access"]);

	private AuthorizationCode CreateAuthCode(
		Guid? clientId = null,
		string redirectUri = "https://example.com/callback",
		string scopes = "profile",
		DateTimeOffset? expiresAt = null) =>
		new(
			HashValue(PlainCode),
			Guid.NewGuid(),
			clientId ?? _activeClient.Id,
			redirectUri,
			scopes,
			new CodeChallenge(HashValue(CodeVerifier)),
			CodeChallengeMethod.S256,
			expiresAt ?? DateTimeOffset.UtcNow.AddMinutes(5));

	private static User CreateUser() =>
		new(
			new Email("user@example.com"),
			"testuser",
			new HashedPassword("$2a$12$examplehashedpasswordvalue"),
			"Test User");

	private static ExchangeTokenCommand ValidCommand() =>
		new(
			"authorization_code",
			PlainCode,
			"dmauth_test_client",
			"https://example.com/callback",
			CodeVerifier,
			null);

	private static string HashValue(string value) =>
		Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

	private const string PlainCode = "test_plain_code";
	private const string UserNotAvailableError = "The user this authorization code was issued to is not available.";
	private const string IssuedBeforePasswordChangeError = "Authorization code was issued before the user's password changed.";
	private const string ConsentNoLongerCoversCodeError = "The user's consent for this client no longer covers this authorization code.";
	private const string CoveringConsentScopes = "openid profile email offline_access";
	private const string ConfidentialSecret = "correct_client_secret";
	private const string ConfidentialSecretHash = "$2a$12$exampleclientsecrethashvalue";
	private static readonly string CodeVerifier = new('v', 43);
}
