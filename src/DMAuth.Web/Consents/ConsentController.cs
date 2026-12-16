using DMAuth.Application.Features.Consents.GetByUser;
using DMAuth.Application.Features.Consents.Revoke;
using DMAuth.Web.Common;
using DMAuth.Web.Common.CurrentUser;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DMAuth.Web.Consents;

/// <summary>
///		Handles HTTP requests for the authenticated user's consents to client applications.
/// </summary>
/// <param name="mediator">
///		The mediator the consent queries and commands are dispatched through.
/// </param>
/// <param name="currentUserService">
///		The service that supplies the authenticated user's identifier.
/// </param>
[Authorize]
[Route("api/consents")]
public sealed class ConsentController(
	IMediator mediator,
	ICurrentUserService currentUserService)
		: ApiControllerBase(mediator)
{
	/// <summary>
	///		Returns every consent the authenticated user has granted, in no specified order.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		200 with the user's consents, or the mapped failure.
	/// </returns>
	[HttpGet]
	[ProducesResponseType<List<GetConsentsByUserResponse>>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	public async Task<IActionResult> GetAllAsync(CancellationToken cancellationToken)
	{
		var query = new GetConsentsByUserQuery(currentUserService.UserId);

		var result = await Mediator.Send(query, cancellationToken);

		return result.IsSuccess
			? Ok(result.Value)
			: MapError(result);
	}

	/// <summary>
	///		Revokes one of the authenticated user's consents, together with the user's refresh
	///		tokens and unused authorization codes for the consented client.
	/// </summary>
	/// <param name="id">
	///		The identifier of the consent to revoke.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		204 when the consent was revoked, or the mapped failure.
	/// </returns>
	[HttpDelete("{id:guid}")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> RevokeAsync(
		Guid id,
		CancellationToken cancellationToken)
	{
		var command = new RevokeConsentCommand(id, currentUserService.UserId);

		var result = await Mediator.Send(command, cancellationToken);

		return result.IsSuccess
			? NoContent()
			: MapError(result);
	}
}
