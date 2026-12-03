namespace DMAuth.Domain.Policies;

/// <summary>
///		Enforces validation rules for PKCE code challenges per RFC 7636.
///		Only the S256 method is supported, so a challenge is the unpadded Base64url encoding
///		of a SHA-256 hash: exactly 43 characters from A-Z, a-z, 0-9, hyphen and underscore.
/// </summary>
public static class CodeChallengePolicy
{
	private const int RequiredLength = 43;

	/// <summary>
	///		Validates a code challenge string against all PKCE format rules.
	/// </summary>
	/// <param name="value">
	///		The code challenge string to validate.
	/// </param>
	/// <returns>
	///		A <see cref="PolicyResult"/> containing any violations found.
	/// </returns>
	public static PolicyResult Validate(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return PolicyResult.NonCompliant(["Code challenge cannot be empty."]);
		}

		var violations = new List<string>();

		if (value.Length is not RequiredLength)
		{
			violations.Add(
				$"Code challenge must be exactly {RequiredLength} characters.");
		}

		if (!IsValidBase64Url(value))
		{
			violations.Add(
				"Code challenge must use only Base64url characters (A-Z, a-z, 0-9, '-', '_').");
		}

		return violations.Count is 0
			? PolicyResult.Compliant()
			: PolicyResult.NonCompliant(violations);
	}

	private static bool IsValidBase64Url(string value) =>
		value.All(character =>
			char.IsAsciiLetterOrDigit(character)
			|| character is '-' or '_');
}
