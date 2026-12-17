using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Users.DeleteAccount;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.User;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Domain.ValueObjects;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Users;

/// <summary>
///		Unit tests for <see cref="DeleteUserAccountHandler"/>.
/// </summary>
public class DeleteUserAccountHandlerTests
{
	private readonly IUserRepository _userRepository;
	private readonly IClientRepository _clientRepository;
	private readonly IPasswordHasher _passwordHasher;
	private readonly IUnitOfWork _unitOfWork;
	private readonly DeleteUserAccountHandler _handler;

	/// <summary>
	///		Creates the repository, password hasher and unit-of-work substitutes and the handler
	///		under test.
	/// </summary>
	public DeleteUserAccountHandlerTests()
	{
		_userRepository = Substitute.For<IUserRepository>();
		_clientRepository = Substitute.For<IClientRepository>();
		_passwordHasher = Substitute.For<IPasswordHasher>();
		_unitOfWork = Substitute.For<IUnitOfWork>();
		_handler = new DeleteUserAccountHandler(
			_userRepository,
			_clientRepository,
			_passwordHasher,
			_unitOfWork);
	}

	/// <summary>
	///		Verifies that with the correct password the handler removes each owned client, then the
	///		user, then saves once, in that order, and succeeds.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithCorrectPassword_RemovesOwnedClientsThenUserAndSavesOnce()
	{
		// Arrange
		var user = CreateUser();
		var firstClient = CreateClient(user.Id);
		var secondClient = CreateClient(user.Id);
		_userRepository.FindByIdAsync(user.Id, Arg.Any<CancellationToken>())
			.Returns(user);
		_passwordHasher.Verify("Secure1!", user.HashedPassword)
			.Returns(true);
		_clientRepository.FindByOwnerIdAsync(user.Id, Arg.Any<CancellationToken>())
			.Returns([firstClient, secondClient]);

		var command = new DeleteUserAccountCommand(
			user.Id,
			"Secure1!");

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		Received.InOrder(() =>
		{
			_clientRepository.Remove(firstClient);
			_clientRepository.Remove(secondClient);
			_userRepository.Remove(user);
			_ = _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
		});
		await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	/// <summary>
	///		Verifies that a wrong password is answered as invalid with the incorrect-password
	///		message, and that nothing is removed or saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WithWrongPassword_ReturnsInvalidAndRemovesNothing()
	{
		// Arrange
		var user = CreateUser();
		_userRepository.FindByIdAsync(user.Id, Arg.Any<CancellationToken>())
			.Returns(user);
		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(false);
		_clientRepository.FindByOwnerIdAsync(user.Id, Arg.Any<CancellationToken>())
			.Returns([CreateClient(user.Id)]);

		var command = new DeleteUserAccountCommand(
			user.Id,
			"WrongPassword1!");

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.Invalid);
		result.Error.Should().Be("Current password is incorrect.");
		await AssertNothingRemovedOrSavedAsync();
	}

	/// <summary>
	///		Verifies that an absent user is answered as not found, and that nothing is removed or
	///		saved.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenUserNotFound_ReturnsNotFound()
	{
		// Arrange
		_userRepository.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
			.Returns((User?)null);

		var command = new DeleteUserAccountCommand(
			Guid.NewGuid(),
			"Secure1!");

		// Act
		var result = await _handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
		result.Error.Should().Be("User not found.");
		await AssertNothingRemovedOrSavedAsync();
	}

	private async Task AssertNothingRemovedOrSavedAsync()
	{
		_clientRepository.DidNotReceive().Remove(Arg.Any<Client>());
		_userRepository.DidNotReceive().Remove(Arg.Any<User>());
		await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	private static User CreateUser()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];

		return new User(
			new Email($"delete-account-{suffix}@example.com"),
			$"delete-account-{suffix}",
			new HashedPassword("$2a$12$hashed"),
			"Delete Account User");
	}

	private static Client CreateClient(Guid ownerId)
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];

		return new Client(
			$"dmauth_delete_account_{suffix}",
			$"Delete Account Client {suffix}",
			ClientType.Public,
			ownerId,
			["https://example.com/callback"],
			["openid"]);
	}
}
