using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Clients.Delete;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Clients;

/// <summary>
///		Unit tests for <see cref="DeleteClientHandler"/>.
/// </summary>
public class DeleteClientHandlerTests
{
	private readonly IClientRepository _clientRepository;
	private readonly IUnitOfWork _unitOfWork;
	private readonly DeleteClientHandler _handler;

	/// <summary>
	///		Creates the repository and unit-of-work substitutes and the handler under test.
	/// </summary>
	public DeleteClientHandlerTests()
	{
		_clientRepository = Substitute.For<IClientRepository>();
		_unitOfWork = Substitute.For<IUnitOfWork>();
		_handler = new DeleteClientHandler(
			_clientRepository,
			_unitOfWork);
	}

	/// <summary>
	///		Verifies that an absent client is answered as not found and that nothing is removed or
	///		saved.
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

		var command = new DeleteClientCommand(Guid.NewGuid(), Guid.NewGuid());

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
		await AssertNothingRemovedOrSavedAsync();
	}

	/// <summary>
	///		Verifies that another owner's client is answered as forbidden and that nothing is
	///		removed or saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenClientBelongsToDifferentOwner_ReturnsForbidden()
	{
		// Arrange
		var client = CreateClient(Guid.NewGuid());
		_clientRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns(client);

		var command = new DeleteClientCommand(Guid.NewGuid(), Guid.NewGuid());

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Forbidden);
		await AssertNothingRemovedOrSavedAsync();
	}

	/// <summary>
	///		Verifies that an owned active client is answered as a conflict, stays active, and that
	///		nothing is removed or saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenClientIsActive_ReturnsConflictAndRemovesNothing()
	{
		// Arrange
		var ownerId = Guid.NewGuid();
		var client = CreateClient(ownerId);
		_clientRepository.FindByIdAsync(client.Id, Arg.Any<CancellationToken>())
			.Returns(client);

		var command = new DeleteClientCommand(client.Id, ownerId);

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Conflict);
		result.Error.Should().Be("Deactivate the client before deleting it.");
		client.IsActive.Should().BeTrue();
		await AssertNothingRemovedOrSavedAsync();
	}

	/// <summary>
	///		Verifies that an owned inactive client is removed through the repository and saved
	///		exactly once, after the removal.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithInactiveClient_RemovesClientAndSavesOnce()
	{
		// Arrange
		var ownerId = Guid.NewGuid();
		var client = CreateClient(ownerId);
		client.Deactivate();
		_clientRepository.FindByIdAsync(client.Id, Arg.Any<CancellationToken>())
			.Returns(client);

		var command = new DeleteClientCommand(client.Id, ownerId);

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_clientRepository.Received(1).Remove(client);
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
		Received.InOrder(() =>
		{
			_clientRepository.Remove(client);
			_unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
		});
	}

	private async Task AssertNothingRemovedOrSavedAsync()
	{
		_clientRepository.DidNotReceive().Remove(Arg.Any<Client>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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
