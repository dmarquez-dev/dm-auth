using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace DMAuth.Tests.Integration.Users;

/// <summary>
///		Integration tests for POST /api/users/me/change-password.
/// </summary>
public class ChangeUserPasswordTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";
	private static readonly string CodeVerifier = new('v', 43);

	[Fact]
	public async Task ChangePassword_WithValidCredentials_Returns204NoContent()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var client = await factory.CreateAuthenticatedClientAsync(
			$"changepw-{suffix}@example.com",
			$"changepw-{suffix}",
			cancellationToken: TestCancellationToken);

		var response = await client.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
	}

	/// <summary>
	///		Verifies that after a password change the old password no longer logs in and the new
	///		password does.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task ChangePassword_WithValidCredentials_OnlyNewPasswordLogsIn()
	{
		// Arrange
		const string oldPassword = "Secure1!";
		const string newPassword = "NewSecure2@";
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var email = $"changepwlogin-{suffix}@example.com";
		var client = await factory.CreateAuthenticatedClientAsync(
			email,
			$"changepwlogin-{suffix}",
			oldPassword,
			cancellationToken: TestCancellationToken);
		var loginClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var changeResponse = await client.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = oldPassword, newPassword },
			TestCancellationToken);
		var oldPasswordResponse = await loginClient.PostAsJsonAsync(
			"/api/users/login",
			new { email, password = oldPassword },
			TestCancellationToken);
		var newPasswordResponse = await loginClient.PostAsJsonAsync(
			"/api/users/login",
			new { email, password = newPassword },
			TestCancellationToken);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		oldPasswordResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		newPasswordResponse.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ChangePassword_WithWrongCurrentPassword_Returns401Unauthorized()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var client = await factory.CreateAuthenticatedClientAsync(
			$"wrongpw-{suffix}@example.com",
			$"wrongpw-{suffix}",
			cancellationToken: TestCancellationToken);

		var response = await client.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "WrongPassword1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task ChangePassword_WhenUnauthenticated_Returns401Unauthorized()
	{
		var client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var response = await client.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task ChangePassword_WithValidCredentials_RevokesOutstandingRefreshTokens()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"changepwrt-{suffix}@example.com",
			$"changepwrt-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var rotateResponse = await RotateRawAsync(httpClient, oauthClientId, refreshToken);
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task ChangePassword_WithWrongCurrentPassword_DoesNotRevokeRefreshTokens()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"wrongpwrt-{suffix}@example.com",
			$"wrongpwrt-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "WrongPassword1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		var rotateResponse = await RotateRawAsync(httpClient, oauthClientId, refreshToken);
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ChangePassword_WhenRacingRotationCommitsWhileChangeIsHeld_RevokesTokenTheRotationIssued()
	{
		// Arrange
		const string passwordChange = "password-change";
		const string rotation = "rotation";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"changepwrace-{suffix}",
			TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var passwordChangePending = httpClient.SendAsync(
			RaceGate.CreateRequest(
				HttpMethod.Post,
				"/api/users/me/change-password",
				JsonContent.Create(new { currentPassword = "Secure1!", newPassword = "NewSecure2@" }),
				passwordChange),
			TestCancellationToken);
		await raceGate.WaitForArrivalAsync(passwordChange, TestCancellationToken);
		var rotationPending = httpClient.SendAsync(
			RaceGate.CreateRequest(
				HttpMethod.Post,
				"/connect/token",
				new FormUrlEncodedContent(
				[
					new("grant_type", "refresh_token"),
					new("client_id", oauthClientId),
					new("refresh_token", refreshToken),
				]),
				rotation),
			TestCancellationToken);
		await raceGate.WaitForArrivalAsync(rotation, TestCancellationToken);

		var rotationResponse = await raceGate.ReleaseAsync(rotation, rotationPending, TestCancellationToken);
		var passwordChangeResponse = await raceGate.ReleaseAsync(
			passwordChange,
			passwordChangePending,
			TestCancellationToken);

		// Assert
		rotationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		passwordChangeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

		var rotationJson = await rotationResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		var issuedRefreshToken = rotationJson.GetProperty("refresh_token").GetString();
		issuedRefreshToken.Should().NotBeNullOrEmpty();

		var issuedTokenResponse = await RotateRawAsync(httpClient, oauthClientId, issuedRefreshToken!);
		issuedTokenResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var issuedTokenJson = await issuedTokenResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		issuedTokenJson.GetProperty("error").GetString().Should().Be("invalid_grant");
	}

	[Fact]
	public async Task ChangePassword_WithValidCredentials_RevokesUnusedAuthorizationCode()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"changepwcode-{suffix}@example.com",
			$"changepwcode-{suffix}",
			cancellationToken: TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);

		// Act
		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);
		var exchangeResponse = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("error").GetString().Should().Be("invalid_grant");
		exchangeJson.GetProperty("error_description").GetString().Should().Be("Authorization code has been revoked.");
	}

	[Fact]
	public async Task ChangePassword_WithValidCredentials_LeavesOtherUsersCodeExchangeable()
	{
		// Arrange
		var changingSuffix = Guid.NewGuid().ToString("N")[..8];
		var changingClient = await factory.CreateAuthenticatedClientAsync(
			$"changepwowner-{changingSuffix}@example.com",
			$"changepwowner-{changingSuffix}",
			cancellationToken: TestCancellationToken);

		var otherSuffix = Guid.NewGuid().ToString("N")[..8];
		var otherClient = await factory.CreateAuthenticatedClientAsync(
			$"changepwother-{otherSuffix}@example.com",
			$"changepwother-{otherSuffix}",
			cancellationToken: TestCancellationToken);

		var otherOAuthClientId = await RegisterClientAsync(otherClient);
		var otherCode = await GrantConsentAndGetCodeAsync(otherClient, otherOAuthClientId);

		// Act
		var changeResponse = await changingClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);
		var exchangeResponse = await ExchangeCodeRawAsync(otherClient, otherOAuthClientId, otherCode);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ChangePassword_WithWrongCurrentPassword_DoesNotRevokeAuthorizationCode()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"wrongpwcode-{suffix}@example.com",
			$"wrongpwcode-{suffix}",
			cancellationToken: TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);

		// Act
		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "WrongPassword1!", newPassword = "NewSecure2@" },
			TestCancellationToken);
		var exchangeResponse = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ChangePassword_WhenExchangeReadCodeBeforeChange_ExchangeFailsWithInvalidGrant()
	{
		// Arrange
		const string exchange = "exchange";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"changepwcoderace-{suffix}",
			TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);

		// Act
		var exchangePending = httpClient.SendAsync(
			RaceGate.CreateRequest(
				HttpMethod.Post,
				"/connect/token",
				CreateExchangeForm(oauthClientId, code),
				exchange),
			TestCancellationToken);
		await raceGate.WaitForArrivalAsync(exchange, TestCancellationToken);

		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		var exchangeResponse = await raceGate.ReleaseAsync(exchange, exchangePending, TestCancellationToken);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("error").GetString().Should().Be("invalid_grant");
		exchangeJson.TryGetProperty("access_token", out _).Should().BeFalse();
	}

	[Fact]
	public async Task ChangePassword_WithValidCredentials_SetsPasswordChangedAt()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var userName = $"changepwstamp-{suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"{userName}@example.com",
			userName,
			cancellationToken: TestCancellationToken);
		var before = DateTimeOffset.UtcNow;

		// Act
		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);
		var after = DateTimeOffset.UtcNow;

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var passwordChangedAt = await ReadPasswordChangedAtAsync(userName);
		passwordChangedAt.Should().NotBeNull();
		passwordChangedAt!.Value.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
	}

	[Fact]
	public async Task ExchangeCode_WhenCreatedBeforePasswordChangedAt_Returns400InvalidGrant()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var userName = $"stampcodebefore-{suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"{userName}@example.com",
			userName,
			cancellationToken: TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var codeRow = await ReadAuthorizationCodeAsync(code);
		await SetPasswordChangedAtAsync(userName, codeRow.CreatedAt.AddTicks(1));

		// Act
		var exchangeResponse = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("error").GetString().Should().Be("invalid_grant");
		exchangeJson.GetProperty("error_description").GetString()
			.Should().Be("Authorization code was issued before the user's password changed.");
		var codeRowAfter = await ReadAuthorizationCodeAsync(code);
		codeRowAfter.RevokedAt.Should().BeNull();
		codeRowAfter.UsedAt.Should().BeNull();
	}

	[Fact]
	public async Task ExchangeCode_WhenCreatedAtPasswordChangedAt_Returns200()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var userName = $"stampcodeequal-{suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"{userName}@example.com",
			userName,
			cancellationToken: TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var codeRow = await ReadAuthorizationCodeAsync(code);
		await SetPasswordChangedAtAsync(userName, codeRow.CreatedAt);

		// Act
		var exchangeResponse = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task RotateToken_WhenCreatedBeforePasswordChangedAt_Returns400InvalidGrantWithoutRevokingIt()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var userName = $"stamptokenbefore-{suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"{userName}@example.com",
			userName,
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);
		var tokenRow = await ReadRefreshTokenAsync(refreshToken);
		await SetPasswordChangedAtAsync(userName, tokenRow.CreatedAt.AddTicks(1));

		// Act
		var rotateResponse = await RotateRawAsync(httpClient, oauthClientId, refreshToken);

		// Assert
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var rotateJson = await rotateResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		rotateJson.GetProperty("error").GetString().Should().Be("invalid_grant");
		rotateJson.GetProperty("error_description").GetString()
			.Should().Be("Refresh token was issued before the user's password changed.");
		var tokenRowAfter = await ReadRefreshTokenAsync(refreshToken);
		tokenRowAfter.RevokedAt.Should().BeNull();
	}

	[Fact]
	public async Task RotateToken_WhenCreatedAtPasswordChangedAt_Returns200()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var userName = $"stamptokenequal-{suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"{userName}@example.com",
			userName,
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);
		var tokenRow = await ReadRefreshTokenAsync(refreshToken);
		await SetPasswordChangedAtAsync(userName, tokenRow.CreatedAt);

		// Act
		var rotateResponse = await RotateRawAsync(httpClient, oauthClientId, refreshToken);

		// Assert
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var rotateJson = await rotateResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		rotateJson.GetProperty("refresh_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ChangePassword_WhenExchangeReadCodeBeforeChange_ExchangeFailsWithStampMessage()
	{
		// Arrange
		const string exchange = "exchange";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"stampcoderace-{suffix}",
			TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);

		// Act
		var exchangePending = httpClient.SendAsync(
			RaceGate.CreateRequest(
				HttpMethod.Post,
				"/connect/token",
				CreateExchangeForm(oauthClientId, code),
				exchange),
			TestCancellationToken);
		await raceGate.WaitForArrivalAsync(exchange, TestCancellationToken);

		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		var exchangeResponse = await raceGate.ReleaseAsync(exchange, exchangePending, TestCancellationToken);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		exchangeResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var exchangeJson = await exchangeResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		exchangeJson.GetProperty("error").GetString().Should().Be("invalid_grant");
		exchangeJson.GetProperty("error_description").GetString()
			.Should().Be("Authorization code was issued before the user's password changed.");
	}

	[Fact]
	public async Task ChangePassword_WhenRotationReadTokenBeforeChange_RotationFailsWithStampMessage()
	{
		// Arrange
		const string rotation = "rotation";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"stamptokenrace-{suffix}",
			TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var rotationPending = httpClient.SendAsync(
			RaceGate.CreateRequest(
				HttpMethod.Post,
				"/connect/token",
				new FormUrlEncodedContent(
				[
					new("grant_type", "refresh_token"),
					new("client_id", oauthClientId),
					new("refresh_token", refreshToken),
				]),
				rotation),
			TestCancellationToken);
		await raceGate.WaitForArrivalAsync(rotation, TestCancellationToken);

		var changeResponse = await httpClient.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = "Secure1!", newPassword = "NewSecure2@" },
			TestCancellationToken);

		var rotationResponse = await raceGate.ReleaseAsync(rotation, rotationPending, TestCancellationToken);

		// Assert
		changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		rotationResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var rotationJson = await rotationResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		rotationJson.GetProperty("error").GetString().Should().Be("invalid_grant");
		rotationJson.GetProperty("error_description").GetString()
			.Should().Be("Refresh token was issued before the user's password changed.");
	}

	private static string HashSecret(string secret) =>
		Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

	private async Task<DateTimeOffset?> ReadPasswordChangedAtAsync(string userName)
	{
		using var serviceScope = factory.Services.CreateScope();
		var dbContext = serviceScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();
		var user = await dbContext.Users
			.AsNoTracking()
			.SingleAsync(storedUser =>
				storedUser.Username == userName,
				TestCancellationToken);

		return user.PasswordChangedAt;
	}

	private async Task SetPasswordChangedAtAsync(
		string userName,
		DateTimeOffset passwordChangedAt)
	{
		using var serviceScope = factory.Services.CreateScope();
		var dbContext = serviceScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();
		var user = await dbContext.Users
			.SingleAsync(storedUser =>
				storedUser.Username == userName,
				TestCancellationToken);

		dbContext.Entry(user)
			.Property(trackedUser =>
				trackedUser.PasswordChangedAt)
			.CurrentValue = passwordChangedAt;
		await dbContext.SaveChangesAsync(TestCancellationToken);
	}

	private async Task<AuthorizationCode> ReadAuthorizationCodeAsync(string code)
	{
		var codeHash = HashSecret(code);
		using var serviceScope = factory.Services.CreateScope();
		var dbContext = serviceScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();

		return await dbContext.AuthorizationCodes
			.AsNoTracking()
			.SingleAsync(authorizationCode =>
				authorizationCode.CodeHash == codeHash,
				TestCancellationToken);
	}

	private async Task<RefreshToken> ReadRefreshTokenAsync(string refreshToken)
	{
		var tokenHash = HashSecret(refreshToken);
		using var serviceScope = factory.Services.CreateScope();
		var dbContext = serviceScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();

		return await dbContext.RefreshTokens
			.AsNoTracking()
			.SingleAsync(storedToken =>
				storedToken.TokenHash == tokenHash,
				TestCancellationToken);
	}

	private async Task<(string OAuthClientId, string RefreshToken)> GetRefreshTokenAsync(
		HttpClient httpClient)
	{
		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);

		return (oauthClientId, json.GetProperty("refresh_token").GetString()!);
	}

	private async Task<string> RegisterClientAsync(HttpClient httpClient)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Test Client",
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid", "offline_access" }
			},
			TestCancellationToken);

		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return body!.OAuthClientId;
	}

	private async Task<string> GrantConsentAndGetCodeAsync(
		HttpClient httpClient,
		string oauthClientId)
	{
		var codeChallenge = Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(CodeVerifier)));

		var formData = new FormUrlEncodedContent(
		[
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("state", "state123"),
			new("code_challenge", codeChallenge),
			new("code_challenge_method", "S256"),
			new("scope", "openid"),
			new("scope", "offline_access"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		var location = response.Headers.Location!.ToString();

		return location.Split("code=")[1].Split('&')[0];
	}

	private async Task<JsonElement> ExchangeCodeAsync(
		HttpClient httpClient,
		string oauthClientId,
		string code)
	{
		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		return await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
	}

	private Task<HttpResponseMessage> ExchangeCodeRawAsync(
		HttpClient httpClient,
		string oauthClientId,
		string code) =>
		httpClient.PostAsync(
			"/connect/token",
			CreateExchangeForm(oauthClientId, code),
			TestCancellationToken);

	private static FormUrlEncodedContent CreateExchangeForm(
		string oauthClientId,
		string code) =>
		new(
		[
			new("grant_type", "authorization_code"),
			new("code", code),
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

	private async Task<HttpResponseMessage> RotateRawAsync(
		HttpClient httpClient,
		string oauthClientId,
		string refreshToken)
	{
		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "refresh_token"),
			new("client_id", oauthClientId),
			new("refresh_token", refreshToken),
		]);

		return await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);
	}
}
