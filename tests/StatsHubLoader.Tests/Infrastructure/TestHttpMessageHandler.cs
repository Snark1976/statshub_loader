using Xunit.Abstractions;

namespace StatsHubLoader.Tests.Infrastructure;

/// <summary>
///     TestHttpMessageHandler to make SendAsync accessible for mocking
/// </summary>
/// <param name="sendAsync"></param>
/// <param name="output"></param>
public class TestHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync,
    ITestOutputHelper output,
    bool addLogs = false)
    : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (addLogs)
            output.WriteLine($"TestHttpMessageHandler: Sending request to {request.RequestUri}, Method: {request.Method}");
        try
        {
            HttpResponseMessage response = await sendAsync(request, cancellationToken);
            return response;
        }
        catch (Exception ex)
        {
            if (addLogs)
                output.WriteLine($"TestHttpMessageHandler: Exception thrown: {ex.GetType().Name} - {ex.Message}");
            throw;
        }
    }
}