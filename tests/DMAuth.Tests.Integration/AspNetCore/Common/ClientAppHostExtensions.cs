using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		Requests the package tests send through a <see cref="ClientAppHost"/>'s browser to the
///		endpoints <see cref="ClientAppEndpoints"/> maps, and to DM Auth.
/// </summary>
public static class ClientAppHostExtensions
{
	/// <summary>
	///		Sends <c>GET {AppOrigin}{appPath}</c> through the browser.
	/// </summary>
	/// <param name="host">
	///		The host whose browser sends the request.
	/// </param>
	/// <param name="appPath">
	///		The app path.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The app's response, unfollowed.
	/// </returns>
	public static Task<HttpResponseMessage> GetAppAsync(
		this ClientAppHost host,
		string appPath,
		CancellationToken cancellationToken) =>
		host.Browser.GetAsync(
			new Uri(ClientAppHost.AppOrigin + appPath),
			cancellationToken);

	/// <summary>
	///		Reads the tokens saved in the session through <see cref="ClientAppEndpoints.TokensPath"/>,
	///		which must answer 200.
	/// </summary>
	/// <param name="host">
	///		The signed-in host.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The saved tokens.
	/// </returns>
	public static async Task<SavedTokens> GetSavedTokensAsync(
		this ClientAppHost host,
		CancellationToken cancellationToken)
	{
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.TokensPath,
			cancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);

		var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

		return new SavedTokens(
			body.GetProperty("accessToken").GetString(),
			body.GetProperty("refreshToken").GetString(),
			body.GetProperty("idToken").GetString(),
			body.GetProperty("expiresAt").GetString());
	}

	/// <summary>
	///		Moves the host's clock to one second past the saved <c>expires_at</c>.
	/// </summary>
	/// <param name="host">
	///		The signed-in host.
	/// </param>
	/// <param name="tokens">
	///		The saved tokens whose expiry to pass.
	/// </param>
	public static void AdvanceClockPastExpiry(
		this ClientAppHost host,
		SavedTokens tokens)
	{
		var expiresAt = DateTimeOffset.ParseExact(
			tokens.ExpiresAt!,
			"o",
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind);

		host.Clock.Advance(expiresAt - host.Clock.GetUtcNow() + TimeSpan.FromSeconds(1));
	}

	/// <summary>
	///		Posts a refresh_token grant for <paramref name="refreshToken"/> to DM Auth's
	///		<c>/connect/token</c> with the account's client id and secret in the form.
	/// </summary>
	/// <param name="host">
	///		The host whose account and browser are used.
	/// </param>
	/// <param name="refreshToken">
	///		The refresh token to present.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		DM Auth's response.
	/// </returns>
	public static Task<HttpResponseMessage> PostRefreshGrantToDmAuthAsync(
		this ClientAppHost host,
		string refreshToken,
		CancellationToken cancellationToken) =>
		host.Browser.PostAsync(
			new Uri($"{ClientAppHost.DmAuthOrigin}/connect/token"),
			new FormUrlEncodedContent(
			[
				new("grant_type", "refresh_token"),
				new("refresh_token", refreshToken),
				new("client_id", host.Account.OAuthClientId),
				new("client_secret", host.Account.ClientSecret),
			]),
			cancellationToken);
}
