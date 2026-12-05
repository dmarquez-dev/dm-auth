using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Sets <c>HttpContext.Connection.RemoteIpAddress</c> for each test request from the
///		<see cref="HeaderName"/> request header, ahead of the rest of the pipeline, so a test can
///		send requests from distinct client addresses, or from no address, through one test server.
///		A request without the header keeps the address the test server gave it.
/// </summary>
public class RemoteAddressStartupFilter
	: IStartupFilter
{
	/// <summary>
	///		The request header carrying the client address the test wants the request to come from.
	/// </summary>
	public const string HeaderName = "X-Test-Remote-Address";

	/// <summary>
	///		The <see cref="HeaderName"/> value that sets the remote address to <see langword="null"/>.
	/// </summary>
	public const string NullAddress = "null";

	/// <summary>
	///		Adds the middleware that sets the remote address before the application's own pipeline.
	/// </summary>
	/// <param name="next">
	///		The application's pipeline configuration, which runs after the added middleware.
	/// </param>
	/// <returns>
	///		The pipeline configuration with the added middleware first.
	/// </returns>
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
		app =>
		{
			app.Use(async (httpContext, nextMiddleware) =>
			{
				if (httpContext.Request.Headers.TryGetValue(HeaderName, out var addressValues))
				{
					var address = addressValues.ToString();

					httpContext.Connection.RemoteIpAddress = address == NullAddress
						? null
						: IPAddress.Parse(address);
				}

				await nextMiddleware(httpContext);
			});

			next(app);
		};
}
