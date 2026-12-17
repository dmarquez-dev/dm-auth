using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Application.Features.Users.GetProfile;
using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Enums;
using DMAuth.Domain.ValueObjects;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DMAuth.Tests.Integration.Consents;

/// <summary>
///		Integration tests for DELETE /api/consents/{id}.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class RevokeConsentTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";

	/// <summary>
	///		Verifies that revoking an owned consent answers 204 and removes it from the
	///		user's consent list.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RevokeConsent_WithOwnedConsent_Returns204AndRemovesIt()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var clientName = $"Revoke Owned Client {suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-owned-{suffix}@example.com",
			$"revoke-owned-{suffix}",
			cancellationToken: TestCancellationToken);

		var registration = await RegisterClientAsync(
			httpClient,
			clientName);
		await GrantConsentAsync(
			httpClient,
			registration.OAuthClientId);
		var consentId = await GetConsentIdAsync(
			httpClient,
			clientName);

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/consents/{consentId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var consents = await GetConsentsAsync(httpClient);
		consents.GetArrayLength().Should().Be(0);
	}

	/// <summary>
	///		Verifies that a request without a session is answered 401.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RevokeConsent_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/consents/{Guid.NewGuid()}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	///		Verifies that a user cannot revoke another user's consent: the request is answered
	///		404 with the not-found message and the consent stays in its owner's list.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RevokeConsent_WhenConsentBelongsToAnotherUser_Returns404AndKeepsIt()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var clientName = $"Revoke Foreign Client {suffix}";
		var userAClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-foreign-a-{suffix}@example.com",
			$"revoke-foreign-a-{suffix}",
			cancellationToken: TestCancellationToken);
		var userBClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-foreign-b-{suffix}@example.com",
			$"revoke-foreign-b-{suffix}",
			cancellationToken: TestCancellationToken);

		var registration = await RegisterClientAsync(
			userAClient,
			clientName);
		await GrantConsentAsync(
			userAClient,
			registration.OAuthClientId);
		var consentId = await GetConsentIdAsync(
			userAClient,
			clientName);

		// Act
		var response = await userBClient.DeleteAsync(
			$"/api/consents/{consentId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("Consent not found.");
		var consents = await GetConsentsAsync(userAClient);
		consents.EnumerateArray()
			.Select(consent =>
				consent.GetProperty("consentId").GetGuid())
			.Should()
			.ContainSingle(listedConsentId =>
				listedConsentId == consentId);
	}

	/// <summary>
	///		Verifies that revoking a consent id that does not exist is answered 404.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RevokeConsent_WithUnknownId_Returns404NotFound()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-unknown-{suffix}@example.com",
			$"revoke-unknown-{suffix}",
			cancellationToken: TestCancellationToken);

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/consents/{Guid.NewGuid()}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("Consent not found.");
	}

	/// <summary>
	///		Verifies that revoking a consent revokes the live refresh tokens and unused
	///		authorization codes of that user for that client, and leaves those of the same
	///		user for another client, and of another user for the same client, untouched.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RevokeConsent_WithOwnedConsent_RevokesOnlyThatUsersGrantsForThatClient()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var clientXName = $"Revoke Scope Client X {suffix}";
		var clientYName = $"Revoke Scope Client Y {suffix}";
		var userAClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-scope-a-{suffix}@example.com",
			$"revoke-scope-a-{suffix}",
			cancellationToken: TestCancellationToken);
		var userBClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-scope-b-{suffix}@example.com",
			$"revoke-scope-b-{suffix}",
			cancellationToken: TestCancellationToken);

		var clientX = await RegisterClientAsync(
			userAClient,
			clientXName);
		var clientY = await RegisterClientAsync(
			userBClient,
			clientYName);

		await GrantConsentAsync(
			userAClient,
			clientX.OAuthClientId);
		await GrantConsentAsync(
			userAClient,
			clientY.OAuthClientId);
		await GrantConsentAsync(
			userBClient,
			clientX.OAuthClientId);

		var userAId = await GetUserIdAsync(userAClient);
		var userBId = await GetUserIdAsync(userBClient);

		var userAClientXToken = CreateRefreshToken(
			userAId,
			clientX.ClientId);
		var userAClientYToken = CreateRefreshToken(
			userAId,
			clientY.ClientId);
		var userBClientXToken = CreateRefreshToken(
			userBId,
			clientX.ClientId);
		var userAClientXCode = CreateAuthorizationCode(
			userAId,
			clientX.ClientId);
		var userAClientYCode = CreateAuthorizationCode(
			userAId,
			clientY.ClientId);
		var userBClientXCode = CreateAuthorizationCode(
			userBId,
			clientX.ClientId);

		using (var seedScope = factory.Services.CreateScope())
		{
			var dbContext = seedScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();
			dbContext.RefreshTokens.AddRange(
				userAClientXToken,
				userAClientYToken,
				userBClientXToken);
			dbContext.AuthorizationCodes.AddRange(
				userAClientXCode,
				userAClientYCode,
				userBClientXCode);
			await dbContext.SaveChangesAsync(TestCancellationToken);
		}

		var consentId = await GetConsentIdAsync(
			userAClient,
			clientXName);

		// Act
		var response = await userAClient.DeleteAsync(
			$"/api/consents/{consentId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);

		using var readScope = factory.Services.CreateScope();
		var readContext = readScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();

		(await ReadTokenRevokedAtAsync(readContext, userAClientXToken.Id)).Should().NotBeNull();
		(await ReadCodeRevokedAtAsync(readContext, userAClientXCode.Id)).Should().NotBeNull();
		(await ReadTokenRevokedAtAsync(readContext, userAClientYToken.Id)).Should().BeNull();
		(await ReadCodeRevokedAtAsync(readContext, userAClientYCode.Id)).Should().BeNull();
		(await ReadTokenRevokedAtAsync(readContext, userBClientXToken.Id)).Should().BeNull();
		(await ReadCodeRevokedAtAsync(readContext, userBClientXCode.Id)).Should().BeNull();
	}

	/// <summary>
	///		Verifies that after a consent is revoked, the next authorization request of that
	///		user for that client is sent to the consent page instead of receiving a code.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RevokeConsent_ThenAuthorize_RedirectsToConsentPage()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var clientName = $"Revoke Authorize Client {suffix}";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"revoke-authorize-{suffix}@example.com",
			$"revoke-authorize-{suffix}",
			cancellationToken: TestCancellationToken);

		var registration = await RegisterClientAsync(
			httpClient,
			clientName);
		await GrantConsentAsync(
			httpClient,
			registration.OAuthClientId);

		var authorizeUrl = BuildAuthorizeUrl(registration.OAuthClientId);
		var consentedResponse = await httpClient.GetAsync(
			authorizeUrl,
			TestCancellationToken);
		consentedResponse.StatusCode.Should().Be(HttpStatusCode.Redirect);
		consentedResponse.Headers.Location!.ToString().Should().Contain("code=");

		var consentId = await GetConsentIdAsync(
			httpClient,
			clientName);

		// Act
		var revokeResponse = await httpClient.DeleteAsync(
			$"/api/consents/{consentId}",
			TestCancellationToken);
		var response = await httpClient.GetAsync(
			authorizeUrl,
			TestCancellationToken);

		// Assert
		revokeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.OriginalString.Should().StartWith("/consent?");
	}

	private async Task<RegisterClientResponse> RegisterClientAsync(
		HttpClient httpClient,
		string clientName)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName,
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Created);

		return (await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken))!;
	}

	private async Task GrantConsentAsync(
		HttpClient httpClient,
		string oauthClientId)
	{
		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("client_id", oauthClientId),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", TestRedirectUri),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync(
			"/connect/consent",
			formData,
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
	}

	private async Task<JsonElement> GetConsentsAsync(HttpClient httpClient)
	{
		var response = await httpClient.GetAsync(
			"/api/consents",
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);

		return await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
	}

	private async Task<Guid> GetConsentIdAsync(
		HttpClient httpClient,
		string clientName)
	{
		var consents = await GetConsentsAsync(httpClient);

		return consents.EnumerateArray()
			.Single(consent =>
				consent.GetProperty("clientName").GetString() == clientName)
			.GetProperty("consentId")
			.GetGuid();
	}

	private async Task<Guid> GetUserIdAsync(HttpClient httpClient)
	{
		var response = await httpClient.GetAsync(
			"/api/users/me",
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var profile = await response.Content.ReadFromJsonAsync<GetUserProfileResponse>(TestCancellationToken);

		return profile!.UserId;
	}

	private async Task<DateTimeOffset?> ReadTokenRevokedAtAsync(
		DmAuthDbContext dbContext,
		Guid tokenId)
	{
		var token = await dbContext.RefreshTokens
			.AsNoTracking()
			.SingleAsync(
				refreshToken =>
					refreshToken.Id == tokenId,
				TestCancellationToken);

		return token.RevokedAt;
	}

	private async Task<DateTimeOffset?> ReadCodeRevokedAtAsync(
		DmAuthDbContext dbContext,
		Guid codeId)
	{
		var code = await dbContext.AuthorizationCodes
			.AsNoTracking()
			.SingleAsync(
				authorizationCode =>
					authorizationCode.Id == codeId,
				TestCancellationToken);

		return code.RevokedAt;
	}

	private static RefreshToken CreateRefreshToken(
		Guid userId,
		Guid clientId) =>
			new(
				$"token-{Guid.NewGuid():N}",
				userId,
				clientId,
				DateTimeOffset.UtcNow.AddDays(1),
				"openid",
				Guid.NewGuid());

	private static AuthorizationCode CreateAuthorizationCode(
		Guid userId,
		Guid clientId) =>
			new(
				$"code-{Guid.NewGuid():N}",
				userId,
				clientId,
				TestRedirectUri,
				"openid",
				new CodeChallenge(new string('A', 43)),
				CodeChallengeMethod.S256,
				DateTimeOffset.UtcNow.AddMinutes(5));

	private static string BuildAuthorizeUrl(string clientId) =>
		$"/connect/authorize" +
		$"?client_id={Uri.EscapeDataString(clientId)}" +
		$"&redirect_uri={Uri.EscapeDataString(TestRedirectUri)}" +
		$"&response_type=code" +
		$"&scope=openid" +
		$"&state=state123" +
		$"&code_challenge={new string('A', 43)}" +
		$"&code_challenge_method=S256";
}
