using Microsoft.AspNetCore.WebUtilities;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		The handler the client-app host adds to the package's named client: it records each request
///		in a <see cref="DmAuthBackchannel"/> and applies the backchannel's interceptor.
///		The client factory builds a new instance for every handler pipeline it creates.
/// </summary>
/// <param name="backchannel">
///		The backchannel to record into.
/// </param>
public sealed class BackchannelRecordingHandler(
	DmAuthBackchannel backchannel)
		: DelegatingHandler
{
	/// <inheritdoc />
	protected override async Task<HttpResponseMessage> SendAsync(
		HttpRequestMessage request,
		CancellationToken cancellationToken)
	{
		var form = new Dictionary<string, string>(StringComparer.Ordinal);

		if (request.Content is FormUrlEncodedContent content)
		{
			await content.LoadIntoBufferAsync(cancellationToken);
			var body = await content.ReadAsStringAsync(cancellationToken);

			foreach (var (name, values) in QueryHelpers.ParseQuery(body))
			{
				form[name] = values.ToString();
			}
		}

		var intercept = backchannel.Record(new BackchannelRequest(
			request.Method,
			request.RequestUri!,
			request.Headers.Authorization is not null,
			form));

		var interceptedResponse = intercept is null
			? null
			: await intercept(
				request,
				cancellationToken);

		if (interceptedResponse is not null)
		{
			interceptedResponse.RequestMessage = request;
			return interceptedResponse;
		}

		return await base.SendAsync(request, cancellationToken);
	}
}
