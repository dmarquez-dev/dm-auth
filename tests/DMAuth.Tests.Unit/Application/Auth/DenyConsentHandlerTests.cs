using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.DenyConsent;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Tests.Unit.Common;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Auth;

public class DenyConsentHandlerTests
	: UnitTestBase
{
	private readonly IClientRepository _clientRepository = Substitute.For<IClientRepository>();
	private readonly DenyConsentHandler _handler;

	public DenyConsentHandlerTests()
	{
		_handler = new DenyConsentHandler(
			_clientRepository);
	}

	[Fact]
	public async Task Handle_WhenClientNotFound_ReturnsNotFound()
	{
		// Arrange
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns((Client?)null);

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
	}

	[Fact]
	public async Task Handle_WhenClientIsInactive_ReturnsForbidden()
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
		result.ErrorType.Should().Be(ResultError.Forbidden);
	}

	[Fact]
	public async Task Handle_WithUnregisteredRedirectUri_ReturnsInvalid()
	{
		// Arrange
		SetupActiveClient();

		var command = ValidCommand() with { RedirectUri = "https://attacker.example/cb" };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
	}

	[Fact]
	public async Task Handle_WithTrailingSlashRedirectUri_ReturnsInvalid()
	{
		// Arrange
		SetupActiveClient();

		var command = ValidCommand() with { RedirectUri = "https://example.com/callback/" };

		// Act
		var result = await _handler.Handle(command, TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
	}

	[Fact]
	public async Task Handle_WithMalformedRedirectUri_ReturnsInvalidWithoutThrowing()
	{
		// Arrange
		SetupActiveClient();

		var command = ValidCommand() with { RedirectUri = "not a url" };

		// Act
		var act = async () =>
			await _handler.Handle(command, TestCancellationToken);

		// Assert
		var result = (await act.Should().NotThrowAsync()).Subject;
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
	}

	[Fact]
	public async Task Handle_WithRegisteredRedirectUri_ReturnsSuccess()
	{
		// Arrange
		SetupActiveClient();

		// Act
		var result = await _handler.Handle(ValidCommand(), TestCancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.ErrorType.Should().Be(ResultError.None);
	}

	private void SetupActiveClient()
	{
		_clientRepository.FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(CreateActiveClient());
	}

	private static Client CreateActiveClient() =>
		new(
			"dmauth_test_client",
			"Test Client",
			ClientType.Public,
			Guid.NewGuid(),
			["https://example.com/callback"],
			["openid", "profile"]);

	private static DenyConsentCommand ValidCommand() =>
		new(
			"dmauth_test_client",
			"https://example.com/callback",
			"state_value");
}
