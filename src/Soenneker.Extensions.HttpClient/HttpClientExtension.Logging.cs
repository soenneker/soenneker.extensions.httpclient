using Microsoft.Extensions.Logging;
using System;
using System.Net;

namespace Soenneker.Extensions.HttpClient;

public static partial class HttpClientExtension
{
    private static readonly Action<ILogger, Uri?, HttpStatusCode, Exception?> _logUnsuccessful =
        LoggerMessage.Define<Uri?, HttpStatusCode>(LogLevel.Error, default, "HTTP request ({uri}) returned a non-successful status code ({statusCode})");

    private static void LogUnsuccessful(ILogger? logger, Uri? uri, HttpStatusCode statusCode)
    {
        if (logger is not null)
            _logUnsuccessful(logger, uri, statusCode, null);
    }
}
