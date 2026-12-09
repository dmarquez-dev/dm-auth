using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Wraps the host's startup validator, recording any exception it throws in a
///		<see cref="StartupFailureRecorder"/> before rethrowing it unchanged.
/// </summary>
/// <param name="innerValidator">
///		The startup validator the application registered.
/// </param>
/// <param name="recorder">
///		The recorder that keeps the validation failure for the test fixture.
/// </param>
public sealed class StartupFailureRecordingValidator(
	IStartupValidator innerValidator,
	StartupFailureRecorder recorder)
		: IStartupValidator
{
	/// <summary>
	///		Runs the application's startup validation and records the exception it throws, if any.
	/// </summary>
	public void Validate()
	{
		try
		{
			innerValidator.Validate();
		}
		catch (Exception exception)
		{
			recorder.RecordFailure(exception);
			throw;
		}
	}
}
