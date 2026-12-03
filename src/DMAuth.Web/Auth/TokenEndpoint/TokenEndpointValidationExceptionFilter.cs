using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DMAuth.Web.Auth.TokenEndpoint;

/// <summary>
///		Answers a <see cref="ValidationException"/> thrown by the mediator pipeline at the token and
///		revocation endpoints with 400 <c>invalid_request</c>, per RFC 6749 section 5.2 and RFC 7009.
///		The <c>error_description</c> is the message of every validation failure, in order, joined
///		with a single space. Every other exception is left to the exception-handling middleware.
/// </summary>
/// <param name="logger">
///		The logger that records each validation failure it answers.
/// </param>
public sealed class TokenEndpointValidationExceptionFilter(
	ILogger<TokenEndpointValidationExceptionFilter> logger)
		: IExceptionFilter
{
	/// <summary>
	///		Replaces the response to a <see cref="ValidationException"/> with a
	///		<see cref="TokenErrorResponse"/> carrying <c>invalid_request</c> and the failure messages,
	///		and marks the exception handled.
	/// </summary>
	/// <param name="context">
	///		The exception context of the failed action.
	/// </param>
	public void OnException(ExceptionContext context)
	{
		if (context.Exception is not ValidationException validationException)
		{
			return;
		}

		var failureMessages = validationException.Errors
			.Select(failure =>
				failure.ErrorMessage)
			.ToList();

		logger.LogInformation(
			"Validation failure on {Method} {Path}: {ErrorCount} error(s).",
			context.HttpContext.Request.Method,
			context.HttpContext.Request.Path,
			failureMessages.Count);

		context.Result = new BadRequestObjectResult(
			TokenErrorResponse.InvalidRequestWithDescription(
				string.Join(' ', failureMessages)));
		context.ExceptionHandled = true;
	}
}
