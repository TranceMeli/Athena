using Athena.Api.Common.Email;

namespace Athena.Api.Features.Identity;

/// <summary>
/// Texts of the system emails (plain text, English). Further languages can be added later by selecting
/// the template by the recipient's language.
/// </summary>
public static class AuthEmails
{
    public static EmailMessage ConfirmEmail(string to, string? displayName, string link) => new(
        to,
        "Please confirm your email address",
        $"""
        {(string.IsNullOrWhiteSpace(displayName) ? "Hello," : $"Hello {displayName},")}

        Welcome to ATHENA. Please confirm your email address using this link:

        {link}

        The link is valid for 24 hours. If you did not register, you can ignore this message.
        """);

    public static EmailMessage ResetPassword(string to, string link) => new(
        to,
        "Reset your password",
        $"""
        Hello,

        You requested a new password for ATHENA. You can set it using this link:

        {link}

        The link is valid for 24 hours and can only be used once. If this wasn't you,
        you can ignore this message and your password will stay the same.
        """);

    public static EmailMessage AccountDeleted(string to) => new(
        to,
        "Your ATHENA account was deleted",
        """
        Hello,

        Your ATHENA account and all content that belonged to it (profile, works, collections, files) were deleted. Comments you wrote on other pages stay there without your name.

        If you did not do this, please contact us right away.
        """);

    public static EmailMessage PasswordChanged(string to) => new(
        to,
        "Your password was changed",
        """
        Hello,

        The password of your ATHENA account was just changed. All other devices were signed out.

        If this wasn't you, reset your password immediately using "Forgot your password?".
        """);

    public static EmailMessage ConfirmNewEmail(string to, string link) => new(
        to,
        "Please confirm your new email address",
        $"""
        Hello,

        This email address was entered as the new address for an ATHENA account. Please confirm it using this link:

        {link}

        The link is valid for 24 hours. If this wasn't you, you can ignore this message.
        """);

    public static EmailMessage EmailChanged(string toOldAddress, string newAddress) => new(
        toOldAddress,
        "Your email address was changed",
        $"""
        Hello,

        The email address of your ATHENA account was changed to {newAddress}.

        If this wasn't you, reset your password immediately and contact support.
        """);

    public static EmailMessage AlreadyRegistered(string to) => new(
        to,
        "Your ATHENA registration",
        """
        Hello,

        An ATHENA account already exists for this email address. You can sign in directly,
        or reset your password if you have forgotten it.

        If you did not try to register, you can ignore this message.
        """);
}
