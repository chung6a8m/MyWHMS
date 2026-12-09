namespace MyWHMS.Common;

[NestedLocalTexts(Prefix = "Site.Session.")]
internal static class SessionTexts
{
    public static readonly LocalText Expired = "Your session has expired";
    public static readonly LocalText DataPreserved = "Your unsaved entries are still on this page. Sign in again to continue.";
    public static readonly LocalText Account = "Account";
    public static readonly LocalText Password = "Password";
    public static readonly LocalText ReAuthenticate = "Sign in again";
    public static readonly LocalText SigningIn = "Signing in…";
    public static readonly LocalText Later = "Later";
    public static readonly LocalText Leave = "Leave this page";
    public static readonly LocalText InvalidCredentials = "The password is incorrect.";
    public static readonly LocalText TooManyAttempts = "Too many sign-in attempts. Wait before trying again.";
    public static readonly LocalText AccountChanged = "This browser is signed in to a different account.";
    public static readonly LocalText ReturnToAccount = "Sign in to the account that opened this page to continue, or leave the page.";
    public static readonly LocalText AccountInactive = "This account is inactive.";
    public static readonly LocalText AccessRevoked = "You no longer have permission to view this page.";
    public static readonly LocalText AccessLocked = "This page is locked to protect its contents.";
    public static readonly LocalText WarehouseScopeDenied = "You no longer have access to the requested warehouse.";
    public static readonly LocalText AntiforgeryRejected = "The request verification token was rejected. Check the session and submit again.";
    public static readonly LocalText ConnectionUnavailable = "Could not reach the server or verify the session. Try again when the connection is available.";
    public static readonly LocalText UnexpectedResponse = "The server returned an unexpected response.";
    public static readonly LocalText OperationNotExecuted = "The operation was blocked before execution.";
    public static readonly LocalText OperationOutcomeUnknown = "The operation result is unknown. Verify the recorded result before trying again.";
    public static readonly LocalText SessionBlocked = "The session blocked this request.";
    public static readonly LocalText Restored = "Signed in again. You can continue working on this page.";
    public static readonly LocalText DownloadReady = "Your session was verified. Select the link again to continue.";
    public static readonly LocalText PageUnverified = "Verify your session to reopen this page.";
    public static readonly LocalText VerifySession = "Verify session";
    public static readonly LocalText ActionAccessRevoked = "You no longer have permission to perform this operation.";
}
