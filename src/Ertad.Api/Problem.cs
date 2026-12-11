using Ertad.Contract;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Ertad;

public enum ErrorCode
{
    Invalid, MissingKey, NotSignedIn, WrongSignIn, WrongRole, NoHousehold, NotFound, LinkNotFound, Changed, EmailInUse, CompanyCodeInUse, GroupClosed, OtherArea,
    AlreadyWanted, InOtherGroup, InSubscription, NotPossibleNow, HouseholdHasOrders, AnswersOpen, OwnerOnly, InUse, AuctionEnded, BidTooHigh, AboveCeiling,
    MinimumTooHigh, BelowFloor, ConfirmNeeded, NotEligible, PlanLimit, NewSupplierLimit, NoPayoutAccount, Suspended, DebtOwed, PayoutAccountInUse, NoSavedCard,
    WrongCode, TooManyTries, TooManyRequests,
    AddressNeeded, CaptainTaken, OverLimit, WindowFull,
}

/// <summary>An action that is refused. The text is a sentence that can be shown. Nothing is saved.</summary>
public class DomainException(ErrorCode code, string text) : Exception(text)
{
    public ErrorCode Code => code;
    public Dictionary<string, string[]>? Errors { get; init; }
    public DateTimeOffset? RetryAt { get; init; }
    public ExistingWish? Wish { get; init; }

    public int Status => code switch
    {
        ErrorCode.Invalid or ErrorCode.MissingKey => 400,
        ErrorCode.NotSignedIn or ErrorCode.WrongSignIn => 401,
        ErrorCode.WrongRole or ErrorCode.NoHousehold => 403,
        ErrorCode.NotFound or ErrorCode.LinkNotFound => 404,
        ErrorCode.TooManyTries or ErrorCode.TooManyRequests => 429,
        _ => 409,
    };

    public static DomainException NotFound() => new(ErrorCode.NotFound, "This does not exist any more.");
    public static DomainException LinkNotFound() => new(ErrorCode.LinkNotFound, "This link no longer works. Ask for a new link.");
    public static DomainException NotNow(string text) => new(ErrorCode.NotPossibleNow, text);
    public static DomainException Invalid(string field, string text) =>
        new(ErrorCode.Invalid, text) { Errors = new() { [field] = [text] } };
}

/// <summary>The problem document of TECHNICAL.md 11.1. Every member is always there.</summary>
public static class ProblemDocument
{
    public static void Complete(ProblemDetailsContext context)
    {
        var extensions = context.ProblemDetails.Extensions;
        extensions.Remove("traceId");
        if (extensions.ContainsKey("code"))
            return;
        var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
        (ErrorCode? code, context.ProblemDetails.Detail) = status switch
        {
            400 => (ErrorCode.Invalid, "Something in this request is missing or wrong."),
            401 => (ErrorCode.NotSignedIn, "Please sign in."),
            403 => (ErrorCode.WrongRole, "This is not for your account."),
            404 or 405 => (ErrorCode.NotFound, "This does not exist."),
            429 => (ErrorCode.TooManyRequests, "Too many requests. Please wait a moment."),
            _ => ((ErrorCode?)null, "Something went wrong on our side. Please try again."),
        };
        Add(extensions, code, null, null, null);
    }

    public static ProblemHttpResult From(DomainException e)
    {
        var extensions = new Dictionary<string, object?>();
        Add(extensions, e.Code, e.Errors, e.RetryAt, e.Wish);
        return TypedResults.Problem(e.Message, statusCode: e.Status, extensions: extensions);
    }

    /// <summary>The same document as text, to keep it as the answer of a key.</summary>
    public static string Json(DomainException e)
    {
        var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails { Status = e.Status, Title = Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(e.Status), Detail = e.Message };
        Add(problem.Extensions, e.Code, e.Errors, e.RetryAt, e.Wish);
        return System.Text.Json.JsonSerializer.Serialize(problem, Config.JsonDefaults.Api);
    }

    private static void Add(IDictionary<string, object?> extensions, ErrorCode? code, object? errors, DateTimeOffset? retryAt, ExistingWish? wish)
    {
        extensions["code"] = code;
        extensions["errors"] = errors;
        extensions["retryAt"] = retryAt;
        extensions["wish"] = wish;
    }
}
