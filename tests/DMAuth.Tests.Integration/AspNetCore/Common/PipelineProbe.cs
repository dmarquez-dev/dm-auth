using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		A middleware ahead of authentication in the client app that tells a test when a request has
///		run as far as it can without waiting: its synchronous part is over, so a request that waits
///		for a refresh is already waiting. Register it as an <see cref="IStartupFilter"/> singleton.
/// </summary>
public sealed class PipelineProbe
	: IStartupFilter
{
	private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

	private TaskCompletionSource? _watched;

	/// <summary>
	///		Watches the next request to enter the client app's pipeline.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the wait.
	/// </param>
	/// <returns>
	///		A task that completes when that request waits or has been answered, and fails after a
	///		timeout.
	/// </returns>
	public Task WatchNextRequestAsync(CancellationToken cancellationToken)
	{
		var watched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Interlocked.Exchange(ref _watched, watched);

		return watched.Task.WaitAsync(
			_timeout,
			cancellationToken);
	}

	/// <inheritdoc />
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
		app =>
		{
			app.Use(async (HttpContext httpContext, RequestDelegate nextMiddleware) =>
			{
				var watched = Interlocked.Exchange(ref _watched, null);

				// Not awaited yet: the call returns once the rest of the pipeline first waits.
				var pipeline = nextMiddleware(httpContext);
				watched?.TrySetResult();

				await pipeline;
			});

			next(app);
		};
}
