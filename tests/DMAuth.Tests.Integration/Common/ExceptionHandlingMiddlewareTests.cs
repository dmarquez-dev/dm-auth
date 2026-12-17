using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Domain.Exceptions;
using DMAuth.Web.Common.Middleware;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Integration tests for <see cref="ExceptionHandlingMiddleware"/>, run on a TestServer host whose
///		pipeline is a recorder of the exception that escapes the middleware, the middleware itself, and
///		one endpoint that throws, either before writing anything or after writing and flushing part of
///		its body. The full API host is not used because it has no endpoint that throws on demand.
/// </summary>
public class ExceptionHandlingMiddlewareTests
	: IntegrationTestBase
{
	private const string EndpointPath = "/throws";

	private static readonly TimeSpan _escapeTimeout = TimeSpan.FromSeconds(10);

	private readonly ILogger<ExceptionHandlingMiddleware> _logger;

	private readonly TaskCompletionSource<Exception?> _escapedException;

	/// <summary>
	///		Creates the logger substitute the middleware writes to and the recorder of the exception
	///		that escapes the middleware.
	/// </summary>
	public ExceptionHandlingMiddlewareTests()
	{
		_logger = Substitute.For<ILogger<ExceptionHandlingMiddleware>>();
		_escapedException = new TaskCompletionSource<Exception?>(
			TaskCreationOptions.RunContinuationsAsynchronously);
	}

	/// <summary>
	///		Verifies that a validation exception thrown after the response started escapes the
	///		middleware as the instance the endpoint threw.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithValidationExceptionAfterResponseStarted_RethrowsOriginalException()
	{
		// Arrange
		var thrown = CreateValidationException();
		using var host = await StartHostAsync(
			thrown,
			startResponse: true);
		using var client = host.GetTestClient();

		// Act
		await client.GetAsync(EndpointPath, TestCancellationToken);
		var escaped = await WaitForEscapedExceptionAsync();

		// Assert
		escaped.Should().BeSameAs(thrown);
	}

	/// <summary>
	///		Verifies that a domain exception thrown after the response started escapes the middleware
	///		as the instance the endpoint threw.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithDomainExceptionAfterResponseStarted_RethrowsOriginalException()
	{
		// Arrange
		var thrown = new DomainException("The account is locked.");
		using var host = await StartHostAsync(
			thrown,
			startResponse: true);
		using var client = host.GetTestClient();

		// Act
		await client.GetAsync(EndpointPath, TestCancellationToken);
		var escaped = await WaitForEscapedExceptionAsync();

		// Assert
		escaped.Should().BeSameAs(thrown);
	}

	/// <summary>
	///		Verifies that an exception of any other type thrown after the response started escapes the
	///		middleware as the instance the endpoint threw. The exception is not an
	///		<see cref="InvalidOperationException"/>, so it cannot be mistaken for the failure to set the
	///		status code of a started response.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithUnexpectedExceptionAfterResponseStarted_RethrowsOriginalException()
	{
		// Arrange
		var thrown = new NotSupportedException("The operation is not supported.");
		using var host = await StartHostAsync(
			thrown,
			startResponse: true);
		using var client = host.GetTestClient();

		// Act
		await client.GetAsync(EndpointPath, TestCancellationToken);
		var escaped = await WaitForEscapedExceptionAsync();

		// Assert
		escaped.Should().BeSameAs(thrown);
	}

	/// <summary>
	///		Verifies that a validation exception thrown after the response started is logged with the
	///		instance the endpoint threw.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithValidationExceptionAfterResponseStarted_LogsOriginalException()
	{
		// Arrange
		var thrown = CreateValidationException();
		using var host = await StartHostAsync(
			thrown,
			startResponse: true);
		using var client = host.GetTestClient();

		// Act
		await client.GetAsync(EndpointPath, TestCancellationToken);
		await WaitForEscapedExceptionAsync();

		// Assert
		GetLoggedExceptions()
			.Should().Contain(loggedException =>
				ReferenceEquals(loggedException, thrown));
	}

	/// <summary>
	///		Verifies that a domain exception thrown after the response started is logged with the
	///		instance the endpoint threw.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithDomainExceptionAfterResponseStarted_LogsOriginalException()
	{
		// Arrange
		var thrown = new DomainException("The account is locked.");
		using var host = await StartHostAsync(
			thrown,
			startResponse: true);
		using var client = host.GetTestClient();

		// Act
		await client.GetAsync(EndpointPath, TestCancellationToken);
		await WaitForEscapedExceptionAsync();

		// Assert
		GetLoggedExceptions()
			.Should().Contain(loggedException =>
				ReferenceEquals(loggedException, thrown));
	}

	/// <summary>
	///		Verifies that an exception of any other type thrown after the response started is logged
	///		with the instance the endpoint threw.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithUnexpectedExceptionAfterResponseStarted_LogsOriginalException()
	{
		// Arrange
		var thrown = new NotSupportedException("The operation is not supported.");
		using var host = await StartHostAsync(
			thrown,
			startResponse: true);
		using var client = host.GetTestClient();

		// Act
		await client.GetAsync(EndpointPath, TestCancellationToken);
		await WaitForEscapedExceptionAsync();

		// Assert
		GetLoggedExceptions()
			.Should().Contain(loggedException =>
				ReferenceEquals(loggedException, thrown));
	}

	/// <summary>
	///		Verifies that a validation exception thrown before the response started is answered with
	///		400, the generic validation message, and the error messages grouped by property name.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithValidationExceptionBeforeResponseStarted_Returns400WithErrorsByProperty()
	{
		// Arrange
		var thrown = CreateValidationException();
		using var host = await StartHostAsync(
			thrown,
			startResponse: false);
		using var client = host.GetTestClient();

		// Act
		var response = await client.GetAsync(EndpointPath, TestCancellationToken);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		body.GetProperty("message").GetString()
			.Should().Be("One or more validation errors occurred.");
		var errors = body.GetProperty("errors")
			.EnumerateObject()
			.ToDictionary(
				property =>
					property.Name,
				property =>
					property.Value
						.EnumerateArray()
						.Select(message =>
							message.GetString())
						.ToArray());
		errors.Should().HaveCount(2);
		errors["Email"].Should().Equal("Email is required.", "Email must be a valid address.");
		errors["Password"].Should().Equal("Password is required.");
	}

	/// <summary>
	///		Verifies that a domain exception thrown before the response started is answered with 400
	///		and the exception's message.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithDomainExceptionBeforeResponseStarted_Returns400WithExceptionMessage()
	{
		// Arrange
		var thrown = new DomainException("The account is locked.");
		using var host = await StartHostAsync(
			thrown,
			startResponse: false);
		using var client = host.GetTestClient();

		// Act
		var response = await client.GetAsync(EndpointPath, TestCancellationToken);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		body.GetProperty("message").GetString()
			.Should().Be("The account is locked.");
	}

	/// <summary>
	///		Verifies that an exception of any other type thrown before the response started is answered
	///		with 500 and the generic error message.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task InvokeAsync_WithUnexpectedExceptionBeforeResponseStarted_Returns500WithGenericMessage()
	{
		// Arrange
		var thrown = new NotSupportedException("The operation is not supported.");
		using var host = await StartHostAsync(
			thrown,
			startResponse: false);
		using var client = host.GetTestClient();

		// Act
		var response = await client.GetAsync(EndpointPath, TestCancellationToken);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
		body.GetProperty("message").GetString()
			.Should().Be("An unexpected error occurred.");
	}

	/// <summary>
	///		Creates a validation exception carrying two failures on one property and one on another.
	/// </summary>
	/// <returns>
	///		The validation exception.
	/// </returns>
	private static ValidationException CreateValidationException() =>
		new(
		[
			new ValidationFailure("Email", "Email is required."),
			new ValidationFailure("Email", "Email must be a valid address."),
			new ValidationFailure("Password", "Password is required.")
		]);

	/// <summary>
	///		Builds and starts a TestServer host that runs the escaping-exception recorder, then
	///		<see cref="ExceptionHandlingMiddleware"/> with the logger substitute, then one endpoint that
	///		throws <paramref name="thrown"/>.
	/// </summary>
	/// <param name="thrown">
	///		The exception the endpoint throws.
	/// </param>
	/// <param name="startResponse">
	///		Whether the endpoint writes and flushes part of its body before it throws, so that the
	///		response has started when the middleware catches the exception.
	/// </param>
	/// <returns>
	///		The started host.
	/// </returns>
	private async Task<IHost> StartHostAsync(
		Exception thrown,
		bool startResponse)
	{
		RequestDelegate endpoint = async context =>
		{
			if (startResponse)
			{
				await context.Response.WriteAsync("partial body", context.RequestAborted);
				await context.Response.Body.FlushAsync(context.RequestAborted);
			}

			throw thrown;
		};

		var host = new HostBuilder()
			.ConfigureWebHost(webHost =>
				webHost
					.UseTestServer()
					.ConfigureServices(services =>
						services
							.AddRouting()
							.AddSingleton(_logger))
					.Configure(app =>
					{
						app.Use(RecordEscapedExceptionAsync);
						app.UseMiddleware<ExceptionHandlingMiddleware>();
						app.UseRouting();
						app.UseEndpoints(endpoints =>
							endpoints.MapGet(EndpointPath, endpoint));
					}))
			.Build();

		await host.StartAsync(TestCancellationToken);

		return host;
	}

	/// <summary>
	///		Runs the rest of the pipeline and records the exception that escapes it, or
	///		<see langword="null"/> when none does.
	/// </summary>
	/// <param name="context">
	///		The current HTTP context.
	/// </param>
	/// <param name="next">
	///		The rest of the pipeline.
	/// </param>
	/// <returns>
	///		A task that completes when the rest of the pipeline has run.
	/// </returns>
	private async Task RecordEscapedExceptionAsync(
		HttpContext context,
		RequestDelegate next)
	{
		try
		{
			await next(context);
			_escapedException.TrySetResult(null);
		}
		catch (Exception exception)
		{
			// Recorded rather than rethrown: the test asserts on the escaping exception itself, and
			// swallowing it here lets the request complete so the client call returns.
			_escapedException.TrySetResult(exception);
		}
	}

	/// <summary>
	///		Waits, with a timeout, for the recorder to see the request leave the middleware.
	/// </summary>
	/// <returns>
	///		The exception that escaped the middleware, or <see langword="null"/> when none did.
	/// </returns>
	private Task<Exception?> WaitForEscapedExceptionAsync() =>
		_escapedException.Task.WaitAsync(
			_escapeTimeout,
			TestCancellationToken);

	/// <summary>
	///		Reads the exception argument of every entry written to the logger substitute.
	/// </summary>
	/// <returns>
	///		The exception of each log entry, <see langword="null"/> for an entry written without one.
	/// </returns>
	private List<Exception?> GetLoggedExceptions() =>
		_logger.ReceivedCalls()
			.Where(call =>
				call.GetMethodInfo().Name == nameof(ILogger.Log))
			.Select(call =>
				call.GetArguments()[3] as Exception)
			.ToList();
}
