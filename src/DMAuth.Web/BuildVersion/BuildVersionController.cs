using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DMAuth.Web.BuildVersion;

/// <summary>
///		Exposes the version of the running API to any caller, signed in or not.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/version")]
public sealed class BuildVersionController
	: ControllerBase
{
	private static readonly string _informationalVersion = typeof(BuildVersionController).Assembly
		.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
		?.InformationalVersion
			?? throw new InvalidOperationException(
				"The DMAuth.Web assembly carries no AssemblyInformationalVersionAttribute.");

	/// <summary>
	///		Returns the informational version the API assembly was built with.
	/// </summary>
	/// <returns>
	///		200 OK with the version document.
	/// </returns>
	[HttpGet]
	[ProducesResponseType<BuildVersionDocument>(StatusCodes.Status200OK)]
	public IActionResult GetVersion()
	{
		return Ok(new BuildVersionDocument(_informationalVersion));
	}
}
