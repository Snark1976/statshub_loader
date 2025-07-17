using FluentAssertions;
using NSubstitute;
using NSubstitute.Core;
using StatsHubLoader.Infrastructure.Http;
using Xunit;

namespace StatsHubLoader.Tests.UnitTests.CustomHttpClient;

public class HttpMetricsTests
{
    private readonly IMetricHistogram _requestDurationMock = Substitute.For<IMetricHistogram>();
    private readonly IMetricCounter _requestsTotalMock = Substitute.For<IMetricCounter>();

    [Fact]
    public void RecordRequest_SuccessfulRequest_RecordsMetrics()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "GET:/api/test";
        int statusCode = 200;
        bool isSuccess = true;
        double durationMs = 150.5;

        // Act
        metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        IEnumerable<ICall>? durationCalls = _requestDurationMock.ReceivedCalls();
        durationCalls.Should().HaveCount(1);
        IEnumerable<ICall>? counterCalls = _requestsTotalMock.ReceivedCalls();
        counterCalls.Should().HaveCount(1);
    }

    [Fact]
    public void RecordRequest_UnsuccessfulRequest_RecordsMetrics()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "POST:/api/error";
        int statusCode = 500;
        bool isSuccess = false;
        double durationMs = 200.0;

        // Act
        metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        IEnumerable<ICall>? durationCalls = _requestDurationMock.ReceivedCalls();
        durationCalls.Should().HaveCount(1);
        IEnumerable<ICall>? counterCalls = _requestsTotalMock.ReceivedCalls();
        counterCalls.Should().HaveCount(1);
    }

    [Fact]
    public void RecordRequest_NullRequestKey_ThrowsArgumentException()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = null!;
        int statusCode = 200;
        bool isSuccess = true;
        double durationMs = 100.0;

        // Act
        Action act = () => metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Request key must not be null or empty.*");
    }

    [Fact]
    public void RecordRequest_EmptyRequestKey_ThrowsArgumentException()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "";
        int statusCode = 200;
        bool isSuccess = true;
        double durationMs = 100.0;

        // Act
        Action act = () => metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Request key must not be null or empty.*");
    }

    [Fact]
    public void RecordRequest_NegativeStatusCode_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "GET:/api/test";
        int statusCode = -1;
        bool isSuccess = true;
        double durationMs = 100.0;

        // Act
        Action act = () => metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("statusCode")
            .WithMessage("statusCode * must be greater than '0'.*");
    }

    [Fact]
    public void RecordRequest_ZeroStatusCode_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "GET:/api/test";
        int statusCode = 0;
        bool isSuccess = true;
        double durationMs = 100.0;

        // Act
        Action act = () => metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("statusCode")
            .WithMessage("statusCode * must be greater than '0'.*");
    }

    [Fact]
    public void RecordRequest_NegativeDuration_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "GET:/api/test";
        int statusCode = 200;
        bool isSuccess = true;
        double durationMs = -1.0;

        // Act
        Action act = () => metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("durationMs")
            .WithMessage("durationMs * must be greater than or equal to '0'.*");
    }

    [Fact]
    public void RecordRequest_ZeroDuration_RecordsMetrics()
    {
        // Arrange
        HttpMetrics metrics = new(_requestDurationMock, _requestsTotalMock);
        string requestKey = "GET:/api/test";
        int statusCode = 200;
        bool isSuccess = true;
        double durationMs = 0.0;

        // Act
        metrics.RecordRequest(requestKey, statusCode, isSuccess, durationMs);

        // Assert
        IEnumerable<ICall>? durationCalls = _requestDurationMock.ReceivedCalls();
        durationCalls.Should().HaveCount(1);
        IEnumerable<ICall>? counterCalls = _requestsTotalMock.ReceivedCalls();
        counterCalls.Should().HaveCount(1);
    }
}