// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     EditProfileFieldsModel.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   The Edit Profile Fields page's state and the order of what it does: read one User's Profile Fields from the
///   Tenant, and save the ones the Admin changed. <see cref="EditProfileFieldsForm" /> only renders it. One per visit
///   to the page (transient), so a save still running from an earlier visit in the same circuit can't write into the
///   next one.
/// </summary>
/// <remarks>
///   Its calls run on the renderer's context and resume on it, since the state they set is what the next render reads.
///   Each takes the page's <see cref="CancellationToken" />: once the page is left, a call that finishes anyway changes
///   nothing. A failure shows only the fixed message its code is allowed (ADR-0001), never the failure's own text.
/// </remarks>
/// <param name="getProfileFields">Reads the User's Profile Fields from the Tenant.</param>
/// <param name="updateProfileFields">Saves the changed Profile Fields, for a confirmed Admin.</param>
public sealed class EditProfileFieldsModel(GetProfileFieldsHandler getProfileFields,
	UpdateProfileFieldsHandler updateProfileFields)
{
	/// <summary>The message for a failed load whose code has no message of its own.</summary>
	public const string GenericLoadFailureMessage = "The User's Profile Fields couldn't be loaded. Try again later.";

	/// <summary>The message for a failed save whose code has no message of its own.</summary>
	public const string GenericSaveFailureMessage = "The Profile Fields couldn't be saved. Try again later.";

	/// <summary>The message for a save that succeeded.</summary>
	public const string SavedMessage = "The Profile Fields were saved.";

	/// <summary>The message for a save refused because the caller isn't a confirmed Admin.</summary>
	public const string AdminRequiredMessage = "Only an Admin can change a User's Profile Fields.";

	private string _userId = string.Empty;

	// The User's Profile Fields as the Tenant holds them, as far as this page knows: what a field is compared with to
	// tell whether the Admin changed it.
	private ProfileFields? _loaded;

	/// <summary>Whether the Profile Fields are still loading: nothing to show yet, form or message.</summary>
	public bool IsLoading => _loaded is null && LoadError is null;

	/// <summary>The failed load's failure, its code with the fixed message the code is allowed; the form doesn't show
	///   then.</summary>
	public ResultError? LoadError { get; private set; }

	/// <summary>The name in the form.</summary>
	public string Name { get; set; } = string.Empty;

	/// <summary>The given name in the form.</summary>
	public string GivenName { get; set; } = string.Empty;

	/// <summary>The family name in the form.</summary>
	public string FamilyName { get; set; } = string.Empty;

	/// <summary>The nickname in the form.</summary>
	public string Nickname { get; set; } = string.Empty;

	/// <summary>The picture URL in the form.</summary>
	public string Picture { get; set; } = string.Empty;

	/// <summary>The email in the form.</summary>
	public string Email { get; set; } = string.Empty;

	/// <summary>Whether a save is running; the "Save" button is disabled meanwhile.</summary>
	public bool Saving { get; private set; }

	/// <summary>The last save's failure, its code with the fixed message the code is allowed.</summary>
	public ResultError? SaveError { get; private set; }

	/// <summary>Whether the last save succeeded.</summary>
	public bool Saved { get; private set; }

	/// <summary>
	///   Reads the Profile Fields of the User the page was opened for and fills the form with them, or sets
	///   <see cref="LoadError" />.
	/// </summary>
	/// <param name="userId">The User's identifier from the page's address, or null or blank when it has none.</param>
	/// <param name="cancellationToken">The page's token, cancelled when the page is left.</param>
	/// <returns>A task that completes once the Profile Fields loaded or failed to, or the page stopped waiting.</returns>
	public async Task LoadAsync(string? userId, CancellationToken cancellationToken)
	{
		_userId = userId ?? string.Empty;
		Result<ProfileFields> result;
		try
		{
			result = await getProfileFields.HandleAsync(new GetProfileFieldsQuery(_userId), cancellationToken)
				.ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page was left, so there's nothing to show.
			return;
		}

		if (result.Failure || result.Value is null)
		{
			string code = result.Error?.Code ?? string.Empty;
			LoadError = new ResultError(code, LoadMessageFor(code));

			return;
		}

		Show(result.Value);
	}

	/// <summary>
	///   Saves the fields whose text differs from what was loaded, one save at a time. The others aren't sent, and
	///   neither is a field that was emptied: a blank field keeps its value in Auth0. A success sets
	///   <see cref="Saved" /> and shows the fields as the Tenant now holds them; a failure keeps what was typed and sets
	///   <see cref="SaveError" />.
	/// </summary>
	/// <param name="admin">The circuit's User now, whom the handler confirms as an Admin.</param>
	/// <param name="cancellationToken">The page's token, cancelled when the page is left.</param>
	/// <returns>A task that completes once the save finished, or the page stopped waiting.</returns>
	public async Task SaveAsync(ClaimsPrincipal admin, CancellationToken cancellationToken)
	{
		if (_loaded is not { } loaded || Saving)
		{
			return;
		}

		Saving = true;
		SaveError = null;
		Saved = false;
		try
		{
			UpdateProfileFieldsCommand command = new(_userId, Changed(Name, loaded.Name),
				Changed(GivenName, loaded.GivenName), Changed(FamilyName, loaded.FamilyName),
				Changed(Nickname, loaded.Nickname), Changed(Picture, loaded.Picture), Changed(Email, loaded.Email));
			Result result = await updateProfileFields.HandleAsync(command, admin, cancellationToken)
				.ConfigureAwait(true);
			// The page was left while the save ran, and the handler finished anyway.
			if (cancellationToken.IsCancellationRequested)
			{
				return;
			}

			if (result.Failure)
			{
				string code = result.Error?.Code ?? string.Empty;
				SaveError = new ResultError(code, SaveMessageFor(code));

				return;
			}

			Show(new ProfileFields(Now(command.Name, loaded.Name), Now(command.GivenName, loaded.GivenName),
				Now(command.FamilyName, loaded.FamilyName), Now(command.Nickname, loaded.Nickname),
				Now(command.Picture, loaded.Picture), Now(command.Email, loaded.Email)));
			Saved = true;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page was left while the save ran, so there's nothing to show.
		}
		finally
		{
			Saving = false;
		}
	}

	// The field's text when the Admin changed it, and null, which isn't sent, when it's what was loaded.
	private static string? Changed(string text, string? loaded)
	{
		return string.Equals(text, loaded ?? string.Empty, StringComparison.Ordinal) ? null : text;
	}

	// What the Tenant holds after a save: the sent value, or the loaded one for a field that wasn't sent or was blank,
	// which the handler leaves out.
	private static string? Now(string? sent, string? loaded)
	{
		return string.IsNullOrWhiteSpace(sent) ? loaded : sent;
	}

	private void Show(ProfileFields fields)
	{
		_loaded = fields;
		Name = fields.Name ?? string.Empty;
		GivenName = fields.GivenName ?? string.Empty;
		FamilyName = fields.FamilyName ?? string.Empty;
		Nickname = fields.Nickname ?? string.Empty;
		Picture = fields.Picture ?? string.Empty;
		Email = fields.Email ?? string.Empty;
	}

	// The allow-lists (ADR-0001): Auth0's own error text went to the log already; the page shows only a fixed message
	// chosen by the code.
	private static string LoadMessageFor(string code)
	{
		return ProfileFieldErrors.MessageFor(code) ?? ManagementApiMessageFor(code) ?? GenericLoadFailureMessage;
	}

	private static string SaveMessageFor(string code)
	{
		// Not RoleChangeErrors' message, which is about Roles.
		if (string.Equals(code, RoleChangeErrors.AdminRequired, StringComparison.Ordinal))
		{
			return AdminRequiredMessage;
		}

		return ProfileFieldErrors.MessageFor(code) ?? ManagementApiMessageFor(code) ?? GenericSaveFailureMessage;
	}

	private static string? ManagementApiMessageFor(string code) => code switch
	{
		ManagementApiErrors.UserNotFound => ManagementApiErrors.UserNotFoundMessage,
		ManagementApiErrors.FieldNotEditable => ManagementApiErrors.FieldNotEditableMessage,
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.Unavailable => ManagementApiErrors.UnavailableMessage,
		_ => null,
	};
}
