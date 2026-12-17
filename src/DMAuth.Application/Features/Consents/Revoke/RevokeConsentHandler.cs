using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Consents.Revoke;

/// <summary>
///		Handles consent revocation by enforcing owner-only access, deleting the consent and
///		revoking the requesting user's refresh tokens and unused authorization codes for the
///		consented client, all in one unit-of-work save.
/// </summary>
/// <param name="consentRepository">
///		The repository the consent is loaded from and removed through.
/// </param>
/// <param name="refreshTokenRepository">
///		The repository the refresh token revocation is staged through.
/// </param>
/// <param name="authorizationCodeRepository">
///		The repository the authorization code revocation is staged through.
/// </param>
/// <param name="unitOfWork">
///		The unit of work that commits the removal and the staged revocations.
/// </param>
public sealed class RevokeConsentHandler(
	IConsentRepository consentRepository,
	IRefreshTokenRepository refreshTokenRepository,
	IAuthorizationCodeRepository authorizationCodeRepository,
	IUnitOfWork unitOfWork)
		: IRequestHandler<RevokeConsentCommand, Result>
{
	/// <summary>
	///		Revokes the consent when it exists and belongs to the requesting user. A consent of
	///		another user is answered exactly as an absent one, and nothing is staged or saved.
	/// </summary>
	/// <param name="request">
	///		The command naming the consent and the requesting user.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A successful result when the consent was revoked; a not-found result otherwise.
	/// </returns>
	public async Task<Result> Handle(
		RevokeConsentCommand request,
		CancellationToken cancellationToken)
	{
		var consent = await consentRepository.FindByIdAsync(
			request.ConsentId,
			cancellationToken);

		if (consent is null || consent.UserId != request.RequestingUserId)
		{
			return Result.NotFound("Consent not found.");
		}

		consentRepository.Remove(consent);

		await refreshTokenRepository.RevokeByUserAndClientAsync(
			request.RequestingUserId,
			consent.ClientId,
			cancellationToken);

		await authorizationCodeRepository.RevokeUnusedByUserAndClientAsync(
			request.RequestingUserId,
			consent.ClientId,
			cancellationToken);

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return Result.Success();
	}
}
