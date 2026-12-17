namespace DMAuth.Web.BuildVersion;

/// <summary>
///		HTTP response body of GET /api/version, serialized as a JSON object whose only property is
///		<c>version</c>.
/// </summary>
/// <param name="Version">
///		The informational version of the running API, for example <c>1.0.57+4902a3a</c> on a build
///		the CI/CD workflow stamped, or <c>1.0.0-dev</c> on a build given no version.
/// </param>
public record BuildVersionDocument(
	string Version);
