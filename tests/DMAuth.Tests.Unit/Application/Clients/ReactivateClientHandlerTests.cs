using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Clients.Reactivate;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Clients;

/// <summary>
///		Unit tests for <see cref="ReactivateClientHandler"/>.
/// </summary>
public class ReactivateClientHandlerTests
{
	private readonly IClientRepository _clientRepository;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ReactivateClientHandler _handler;

	/// <summary>
	///		Creates the repository and unit-of-work substitutes and the handler under test.
	/// </summary>
	public ReactivateClientHandlerTests()
	{
		_clientRepository = Substitute.For<IClientRepository>();
		_unitOfWork = Substitute.For<IUnitOfWork>();
		_handler = new ReactivateClientHandler(
			_clientRepository,
			_unitOfWork);
	}

	/// <summary>
	///		Verifies that an absent client is answered as not found and that nothing is saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenClientNotFound_ReturnsNotFound()
	{
		// Arrange
		_clientRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns((Client?)null);

		var command = new ReactivateClientCommand(Guid.NewGuid(), Guid.NewGuid());

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
		result.Error.Should().Be("Client not found.");
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	/// <summary>
	///		Verifies that another owner's inactive client is answered as forbidden, stays inactive,
	///		and that nothing is saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenClientBelongsToDifferentOwner_ReturnsForbidden()
	{
		// Arrange
		var client = CreateClient(Guid.NewGuid());
		client.Deactivate();
		_clientRepository.FindByIdAsync(client.Id, Arg.Any<CancellationToken>())
			.Returns(client);

		var command = new ReactivateClientCommand(client.Id, Guid.NewGuid());

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Forbidden);
		result.Error.Should().Be("You do not have access to this client.");
		client.IsActive.Should().BeFalse();
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	/// <summary>
	///		Verifies that an already active client is answered as a conflict without a domain
	///		exception and that nothing is saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenClientAlreadyActive_ReturnsConflictWithoutSaving()
	{
		// Arrange
		var ownerId = Guid.NewGuid();
		var client = CreateClient(ownerId);
		_clientRepository.FindByIdAsync(client.Id, Arg.Any<CancellationToken>())
			.Returns(client);

		var command = new ReactivateClientCommand(client.Id, ownerId);

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Conflict);
		result.Error.Should().Be("Client is already active.");
		client.IsActive.Should().BeTrue();
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	/// <summary>
	///		Verifies that an owned inactive client is reactivated and saved exactly once.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithInactiveClient_ReactivatesAndSavesOnce()
	{
		// Arrange
		var ownerId = Guid.NewGuid();
		var client = CreateClient(ownerId);
		client.Deactivate();
		_clientRepository.FindByIdAsync(client.Id, Arg.Any<CancellationToken>())
			.Returns(client);

		var command = new ReactivateClientCommand(client.Id, ownerId);

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		client.IsActive.Should().BeTrue();
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	private static Client CreateClient(Guid ownerId) =>
		new(
			"dma_testclientid",
			"Test Client",
			ClientType.Public,
			ownerId,
			["https://example.com/callback"],
			["openid"]);
}
