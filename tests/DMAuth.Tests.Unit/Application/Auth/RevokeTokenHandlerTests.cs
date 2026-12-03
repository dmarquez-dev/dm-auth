using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.RevokeToken;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Domain.ValueObjects;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Auth;

public class RevokeTokenHandlerTests
	: UnitTestBase
{
	private readonly IClientRepository _clientRepository = Substitute.For<IClientRepository>();
	private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
	private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
	private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
	private readonly RevokeTokenHandler _handler;
	private readonly Client _activeClient = CreateActiveClient();

	public RevokeTokenHandlerTests()
	{
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(_activeClient);

		_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>())
			.Returns(true);

		_handler = new RevokeTokenHandler(
			_clientRepository,
			_refreshTokenRepository,
			_passwordHasher,
			_unitOfWork);
	}

	[Fact]
	public async Task Handle_WhenTokenNotFound_ReturnsSuccess()
	{
		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((RefreshToken?)null);

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_WhenTokenNotFound_DoesNotSaveChanges()
	{
		// Arrange
		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((RefreshToken?)null);

		// Act
		await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenTokenAlreadyRevoked_ReturnsSuccess()
	{
		var token = CreateActiveRefreshToken();
		token.Revoke();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_WhenTokenAlreadyRevoked_DoesNotSaveChanges()
	{
		// Arrange
		var token = CreateActiveRefreshToken();
		token.Revoke();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		// Act
		await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenTokenIsActive_RevokesTokenAndCommitsThroughTrySaveChanges()
	{
		// Arrange
		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		// Act
		await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		token.RevokedAt.Should().NotBeNull();
		await _unitOfWork.Received(1).TrySaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenRevocationLosesRaceToRotation_ReturnsSuccess()
	{
		// Arrange
		var token = CreateActiveRefreshToken();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		_unitOfWork.TrySaveChangesAsync(Arg.Any<CancellationToken>())
			.Returns(false);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().BeTrue();
		await _unitOfWork.Received(1).TrySaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenTokenIsActive_ReturnsSuccess()
	{
		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(CreateActiveRefreshToken());

		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_WhenTokenIssuedToAnotherClient_DoesNotRevokeToken()
	{
		// Arrange
		var token = CreateActiveRefreshToken(Guid.NewGuid());

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		token.RevokedAt.Should().BeNull();
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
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
		await _refreshTokenRepository.DidNotReceive().FindByTokenHashAsync(
			Arg.Any<string>(),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenClientIsInactive_ReturnsInvalidClient()
	{
		// Arrange
		_activeClient.Deactivate();

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Unauthorized);
		result.Error.Should().Be("invalid_client");
		await _refreshTokenRepository.DidNotReceive().FindByTokenHashAsync(
			Arg.Any<string>(),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task Handle_WhenConfidentialClientSecretIsWrong_ReturnsInvalidClientWithoutLookingUpToken()
	{
		// Arrange
		var client = SetupConfidentialClient();

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(CreateActiveRefreshToken(client.Id));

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

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(CreateActiveRefreshToken(client.Id));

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
	public async Task Handle_WhenConfidentialClientSecretIsCorrect_RevokesOwnToken()
	{
		// Arrange
		var client = SetupConfidentialClient();
		var token = CreateActiveRefreshToken(client.Id);

		_refreshTokenRepository.FindByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(token);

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
		token.RevokedAt.Should().NotBeNull();
		await _unitOfWork.Received(1).TrySaveChangesAsync(Arg.Any<CancellationToken>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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

	private static Client CreateActiveClient() =>
		new(
			"dmauth_test_client",
			"Test Client",
			ClientType.Public,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile", "offline_access"]);

	private RefreshToken CreateActiveRefreshToken(Guid? clientId = null) =>
		new(
			HashValue(PlainToken),
			Guid.NewGuid(),
			clientId ?? _activeClient.Id,
			DateTimeOffset.UtcNow.AddDays(30),
			"openid profile",
			Guid.NewGuid());

	private static RevokeTokenCommand ValidCommand() =>
		new(
			"dmauth_test_client",
			PlainToken,
			null);

	private static string HashValue(string value) =>
		Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

	private const string PlainToken = "test_plain_refresh_token";
	private const string ConfidentialSecret = "correct_client_secret";
	private const string ConfidentialSecretHash = "$2a$12$exampleclientsecrethashvalue";
}
