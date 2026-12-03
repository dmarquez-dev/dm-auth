namespace DMAuth.Domain.Policies;

/// <summary>
///		Enforces validation rules for PKCE code verifiers per RFC 7636 section 4.1.
///		A verifier is 43 to 128 characters drawn from the unreserved set:
///		A-Z, a-z, 0-9, hyphen, period, underscore and tilde.
/// </summary>
public static class CodeVerifierPolicy
{
	private const int MinimumLength = 43;
	private const int MaximumLength = 128;

	/// <summary>
	///		Validates a code verifier string against the RFC 7636 length and character rules.
	///		Never throws; every failure is reported as a violation.
	/// </summary>
	/// <param name="value">
	///		The code verifier string to validate.
	/// </param>
	/// <returns>
	///		A <see cref="PolicyResult"/> containing any violations found.
	/// </returns>
	public static PolicyResult Validate(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return PolicyResult.NonCompliant(["Code verifier cannot be empty."]);
		}

		var violations = new List<string>();

		if (value.Length is < MinimumLength or > MaximumLength)
		{
			violations.Add(
				$"Code verifier must be between {MinimumLength} and {MaximumLength} characters.");
		}

		if (!IsUnreserved(value))
		{
			violations.Add(
				"Code verifier must use only unreserved characters (A-Z, a-z, 0-9, '-', '.', '_', '~').");
		}

		return violations.Count is 0
			? PolicyResult.Compliant()
			: PolicyResult.NonCompliant(violations);
	}

	private static bool IsUnreserved(string value) =>
		value.All(character =>
			char.IsAsciiLetterOrDigit(character)
			|| character is '-' or '.' or '_' or '~');
}
