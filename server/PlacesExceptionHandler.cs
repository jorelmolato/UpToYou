using Microsoft.AspNetCore.Diagnostics;
using UpToYou.Application;

namespace UpToYou.Api;

public sealed class PlacesExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not PlacesException placesException) return false;

        var (status, detail) = placesException.Failure switch
        {
            PlacesFailure.NotConfigured => (503, "Google Places is not configured. Add an API key on the server."),
            PlacesFailure.ServiceError => (502, "Google Places couldn't complete the search. Check the server configuration and try again."),
            PlacesFailure.Unreachable => (502, "Couldn't reach Google Places. Please try again."),
            PlacesFailure.InvalidResponse => (502, "Google Places returned an unexpected response."),
            PlacesFailure.Timeout => (504, "Google Places took too long to respond. Please try again."),
            _ => throw new InvalidOperationException("Unknown Places failure.", exception)
        };
        await Results.Problem(detail, statusCode: status).ExecuteAsync(context);
        return true;
    }
}
