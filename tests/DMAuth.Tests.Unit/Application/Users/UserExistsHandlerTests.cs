using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Users.Exists;
using DMAuth.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace DMAuth.Tests.Unit.Application.Users;

/// <summary>
///		Unit tests for <see cref="UserExistsHandler"/>.
/// </summary>
public class UserExistsHandlerTests
{
	private readonly IUserRepository _userRepository;
	private readonly UserExistsHandler _handler;

	/// <summary>
	///		Creates the user repository substitute and the handler under test.
	/// </summary>
	public UserExistsHandlerTests()
	{
		_userRepository = Substitute.For<IUserRepository>();
		_handler = new UserExistsHandler(_userRepository);
	}

	/// <summary>
	///		Verifies that the handler succeeds when the repository reports that a user with the
	///		queried identifier exists.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenUserExists_ReturnsSuccess()
	{
		// Arrange
		var userId = Guid.NewGuid();
		_userRepository.ExistsByIdAsync(userId, Arg.Any<CancellationToken>())
			.Returns(true);

		var query = new UserExistsQuery(userId);

		// Act
		var result = await _handler.Handle(query, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.ErrorType.Should().Be(ResultError.None);
	}

	/// <summary>
	///		Verifies that the handler returns a not-found failure when the repository reports that
	///		no user has the queried identifier.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_WhenUserNotFound_ReturnsNotFound()
	{
		// Arrange
		var userId = Guid.NewGuid();
		_userRepository.ExistsByIdAsync(userId, Arg.Any<CancellationToken>())
			.Returns(false);

		var query = new UserExistsQuery(userId);

		// Act
		var result = await _handler.Handle(query, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeFalse();
		result.ErrorType.Should().Be(ResultError.NotFound);
		result.Error.Should().Contain("User not found");
	}
}
