using System.Diagnostics.CodeAnalysis;
using DMAuth.Domain.Exceptions;
using DMAuth.Domain.Policies;

namespace DMAuth.Domain.ValueObjects;

/// <summary>
///		Represents a validated and normalized email address.
/// </summary>
public record Email
{
	/// <summary>
	///		The email address string: the trimmed, lowercase canonical form for an email created
	///		through the constructor or <see cref="TryCreate"/>, or the stored value exactly for an email
	///		loaded through <see cref="Rehydrate"/>.
	/// </summary>
	public string Value { get; }

	/// <summary>
	///		Creates a new email value object after validating it against <see cref="EmailPolicy"/>.
	///		Once validation passes, the value is trimmed of leading and trailing white space
	///		and lower-cased.
	/// </summary>
	/// <param name="value">
	///		The raw email address string to validate.
	/// </param>
	/// <exception cref="DomainException">
	///		Thrown when the email violates any email policy rule.
	/// </exception>
	public Email(string value)
	{
		var result = EmailPolicy.Validate(value);

		if (!result.IsCompliant)
		{
			throw new DomainException(result.ViolationSummary);
		}

		Value = ToCanonicalForm(value);
	}

	/// <summary>
	///		Creates an email value object holding a value that is already final.
	///		Used only by <see cref="TryCreate"/> and <see cref="Rehydrate"/>.
	/// </summary>
	/// <param name="finalValue">
	///		The value to store exactly as given.
	/// </param>
	/// <param name="isFinal">
	///		Present only to distinguish this constructor's signature from the public validating one.
	/// </param>
	private Email(
		string finalValue,
		bool isFinal)
	{
		Value = finalValue;
	}

	/// <summary>
	///		Attempts to create an email value object without throwing.
	///		Succeeds exactly when the constructor would, and then yields the same canonical value.
	/// </summary>
	/// <param name="value">
	///		The raw email address string to validate; <see langword="null"/> is rejected.
	/// </param>
	/// <param name="email">
	///		The created email when the value is valid; otherwise <see langword="null"/>.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when the value complies with <see cref="EmailPolicy"/>;
	///		otherwise <see langword="false"/>.
	/// </returns>
	public static bool TryCreate(
		string? value,
		[NotNullWhen(true)] out Email? email)
	{
		if (value is null || !EmailPolicy.Validate(value).IsCompliant)
		{
			email = null;

			return false;
		}

		email = new Email(
			ToCanonicalForm(value),
			true);

		return true;
	}

	/// <summary>
	///		Loads an email value object from a stored value, skipping validation and normalization.
	///		Exists for loading stored values only, so that a value persisted under an earlier,
	///		looser rule still loads; never use it to create an email from caller input.
	/// </summary>
	/// <param name="storedValue">
	///		The value read from storage, kept exactly as given.
	/// </param>
	/// <returns>
	///		An email whose <see cref="Value"/> is <paramref name="storedValue"/>.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///		Thrown when <paramref name="storedValue"/> is <see langword="null"/>.
	/// </exception>
	public static Email Rehydrate(string storedValue)
	{
		ArgumentNullException.ThrowIfNull(storedValue);

		return new Email(
			storedValue,
			true);
	}

	/// <summary>
	///		Converts a value that has passed <see cref="EmailPolicy"/> to its canonical form.
	/// </summary>
	/// <param name="compliantValue">
	///		A value already judged compliant by <see cref="EmailPolicy"/>.
	/// </param>
	/// <returns>
	///		The value trimmed of leading and trailing white space and lower-cased.
	/// </returns>
	private static string ToCanonicalForm(string compliantValue) =>
		compliantValue
			.Trim()
			.ToLowerInvariant();
}
