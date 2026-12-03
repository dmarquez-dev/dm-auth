using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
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
		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "authorization_code"),
			new("code", code),
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		return await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
	}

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
