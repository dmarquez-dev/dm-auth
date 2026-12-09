namespace DMAuth.Domain.Policies;

/// <summary>
///		Enforces validation rules for email addresses.
/// </summary>
public static class EmailPolicy
{
	private const int MaximumLength = 256;

	private const char FirstPrintableAsciiCharacter = '!';

	private const char LastPrintableAsciiCharacter = '~';

	/// <summary>
	///		Validates an email address string against all email rules.
	///		The value is judged with its leading and trailing white space removed;
	///		what remains must contain only printable ASCII characters (U+0021 to U+007E).
	/// </summary>
	/// <param name="value">
	///		The raw email address string to validate.
	/// </param>
	/// <returns>
	///		A <see cref="PolicyResult"/> containing any violations found.
	/// </returns>
	public static PolicyResult Validate(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return PolicyResult.NonCompliant(["Email cannot be empty."]);
		}

		var trimmedValue = value.Trim();
		var violations = new List<string>();

		if (trimmedValue.Length > MaximumLength)
		{
			violations.Add($"Email must not exceed {MaximumLength} characters.");
		}

		if (!trimmedValue.Contains('@'))
		{
			violations.Add("Email format is invalid.");
		}

		if (trimmedValue.AsSpan().ContainsAnyExceptInRange(FirstPrintableAsciiCharacter, LastPrintableAsciiCharacter))
		{
			violations.Add("Email must contain only printable ASCII characters.");
		}

		return violations.Count is 0
			? PolicyResult.Compliant()
			: PolicyResult.NonCompliant(violations);
	}
}
