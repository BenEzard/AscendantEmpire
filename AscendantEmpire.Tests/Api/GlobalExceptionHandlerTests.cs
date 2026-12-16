using AscendantEmpire.Api.Middleware.ExceptionHandling;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NSubstitute;

using System.Text.Json;

namespace AscendantEmpire.Tests.Api;

/// <summary>
/// Covers <see cref="GlobalExceptionHandler"/> directly, without a host.
/// </summary>
/// <remarks>
/// <para>
/// The lowest database tier described in <c>testing.md</c> — <b>no database at all</b>. The handler takes a logger and the hosting environment and touches
/// nothing else, so a <see cref="DefaultHttpContext"/> is the whole world it needs.
/// </para>
/// <para>
/// There is deliberately no test here for a cancelled request or for a response that has already started. <c>ExceptionHandlerMiddlewareImpl</c> answers both
/// of those itself — 499 for the first, a rethrow for the second — before it consults any <c>IExceptionHandler</c>, so a test asserting this class handles
/// them would pass while describing something the application never does.
/// </para>
/// </remarks>
[TestFixture]
public sealed class GlobalExceptionHandlerTests
{
    /// <summary>
    /// Stands in for the id Kestrel assigns a real request. Distinctive enough that finding it in a response body proves where it came from.
    /// </summary>
    private const string TestCorrelationId = "0HTESTCORRELATION:00000007";

    /// <summary>
    /// The message an unhandled exception carries. Every assertion about leaking checks for this string specifically.
    /// </summary>
    private const string SensitiveExceptionMessage = "Invalid column name 'PlayerSecretColumn' on table 'Game.Player'.";

    [Test, Description("An escaped exception answers with the API's own error contract and a 500, not a framework ProblemDetails body.")]
    public async Task TryHandleAsync_AnswersWithTheErrorContract_ForAnUnhandledException()
    {
        DefaultHttpContext httpContext = CreateHttpContext();
        GlobalExceptionHandler handler = CreateHandler(Environments.Production, out CapturingLogger<GlobalExceptionHandler> logger);

        bool handled = await handler.TryHandleAsync(httpContext, new InvalidOperationException(SensitiveExceptionMessage), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(handled, Is.True,
                "the handler is the last word on an escaped exception — returning false would hand the caller a ProblemDetails body instead");
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
            Assert.That(httpContext.Response.ContentType, Does.StartWith("application/json"));
            Assert.That(ReadErrors(httpContext), Has.Exactly(1).Items);

            // Named only so the unused-variable warning does not push a reader to delete the capture the other tests rely on.
            Assert.That(logger.LastException, Is.TypeOf<InvalidOperationException>());
        }
    }

    // Literals rather than Environments.Production: those are static readonly fields, which an attribute argument may not be.
    [TestCase("Production", Description = "In Production the exception text would reach real users, so only the correlation id may be returned.")]
    [TestCase("Testing", Description = "Testing is the environment ApiTestFactory boots, so this is the case the over-HTTP pipeline test observes.")]
    public async Task TryHandleAsync_TellsTheCallerNothingAboutTheException_OutsideDevelopment(string environmentName)
    {
        DefaultHttpContext httpContext = CreateHttpContext();
        GlobalExceptionHandler handler = CreateHandler(environmentName, out CapturingLogger<GlobalExceptionHandler> _);

        await handler.TryHandleAsync(httpContext, new InvalidOperationException(SensitiveExceptionMessage), CancellationToken.None);

        string[] errors = ReadErrors(httpContext);

        Assert.That(errors, Has.Exactly(1).Items);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(errors[0], Does.Contain(TestCorrelationId), "the correlation id is the only thing that makes a reported failure traceable");
            Assert.That(errors[0], Does.Not.Contain(SensitiveExceptionMessage));
            Assert.That(errors[0], Does.Not.Contain(nameof(InvalidOperationException)));
        }
    }

    /// <remarks>
    /// "Testing" is the environment <see cref="ApiTestFactory"/> boots, so the case above is what <see cref="ExceptionHandlingPipelineTests"/> asserts over
    /// HTTP. Development is the developer's own machine, where losing the stack-trace page entirely would be a step backwards and nothing is at risk.
    /// </remarks>
    [Test, Description("Development is the one environment that appends the exception detail, since nothing is at risk locally.")]
    public async Task TryHandleAsync_AddsTheExceptionDetail_InDevelopment()
    {
        DefaultHttpContext httpContext = CreateHttpContext();
        GlobalExceptionHandler handler = CreateHandler(Environments.Development, out CapturingLogger<GlobalExceptionHandler> _);

        await handler.TryHandleAsync(httpContext, new InvalidOperationException(SensitiveExceptionMessage), CancellationToken.None);

        string[] errors = ReadErrors(httpContext);

        Assert.That(errors, Has.Length.EqualTo(2));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(errors[0], Does.Contain(TestCorrelationId));
            Assert.That(errors[1], Is.EqualTo($"{nameof(InvalidOperationException)}: {SensitiveExceptionMessage}"));
        }
    }

    [Test, Description("The correlation id is in a header as well as the body, for callers and proxies that keep only headers.")]
    public async Task TryHandleAsync_PutsTheCorrelationIdInTheResponseHeader()
    {
        DefaultHttpContext httpContext = CreateHttpContext();
        GlobalExceptionHandler handler = CreateHandler(Environments.Production, out CapturingLogger<GlobalExceptionHandler> _);

        await handler.TryHandleAsync(httpContext, new InvalidOperationException(SensitiveExceptionMessage), CancellationToken.None);

        Assert.That(httpContext.Response.Headers[GlobalExceptionHandler.CorrelationIdHeaderName].ToString(), Is.EqualTo(TestCorrelationId));
    }

    /// <remarks>
    /// The correlation id has to be in the rendered message, not merely attached as a property: the Serilog output template in <c>appsettings.json</c> writes
    /// <c>{Message:lj}{NewLine}{Exception}</c> and nothing else, so an id carried only as structured state would never reach the log file.
    /// </remarks>
    [Test, Description("The log is the only place the stack trace now survives, so it must be an Error quoting the correlation id.")]
    public async Task TryHandleAsync_LogsTheExceptionAsAnError_QuotingTheCorrelationId()
    {
        DefaultHttpContext httpContext = CreateHttpContext();
        GlobalExceptionHandler handler = CreateHandler(Environments.Production, out CapturingLogger<GlobalExceptionHandler> logger);
        InvalidOperationException exception = new(SensitiveExceptionMessage);

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        Assert.That(logger.Entries, Has.Exactly(1).Items);

        CapturedLogEntry entry = logger.Entries[0];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Error));
            Assert.That(entry.Exception, Is.SameAs(exception),
                "the log is the only place the stack trace survives now that the response does not carry it");
            Assert.That(entry.Message, Does.Contain(TestCorrelationId));
            Assert.That(entry.Message, Does.Contain("/player/forces"));
        }
    }

    /// <remarks>
    /// A request the server could not read at all. The status and the message both come from the framework, so returning them leaks nothing, and the caller
    /// gets to know that the request was the problem rather than the server. Logged as a warning for the same reason.
    /// </remarks>
    [Test, Description("A malformed request keeps its framework status and message, and logs as a Warning rather than an Error.")]
    public async Task TryHandleAsync_HonoursTheStatusOnABadHttpRequestException()
    {
        const string frameworkMessage = "Request body too large. The max request body size is 30000000 bytes.";

        DefaultHttpContext httpContext = CreateHttpContext();
        GlobalExceptionHandler handler = CreateHandler(Environments.Production, out CapturingLogger<GlobalExceptionHandler> logger);

        await handler.TryHandleAsync(httpContext, new BadHttpRequestException(frameworkMessage, StatusCodes.Status413PayloadTooLarge), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(StatusCodes.Status413PayloadTooLarge));
            Assert.That(ReadErrors(httpContext), Is.EqualTo(new[] { frameworkMessage }));
            Assert.That(logger.Entries.Select(entry => entry.Level), Is.EqualTo(new[] { LogLevel.Warning }));
        }
    }

    /// <remarks>
    /// Unreachable in the running application, since <c>TryHandleAsync</c> handles everything. It is pinned anyway because it is what the caller would get if
    /// the handler were ever unregistered, and a fallback that answered in a different shape would be worse than no fallback at all.
    /// </remarks>
    [Test, Description("The fallback answers in the same shape, so unregistering the handler would not change the error contract.")]
    public async Task WriteFallbackResponseAsync_AnswersInTheSameShape()
    {
        DefaultHttpContext httpContext = CreateHttpContext();

        await GlobalExceptionHandler.WriteFallbackResponseAsync(httpContext);

        string[] errors = ReadErrors(httpContext);

        Assert.That(errors, Has.Exactly(1).Items);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
            Assert.That(httpContext.Response.ContentType, Does.StartWith("application/json"));
            Assert.That(errors[0], Does.Contain(TestCorrelationId));
        }
    }

    /// <summary>
    /// Builds a handler for the given environment, handing back the logger so the caller can assert on what was written.
    /// </summary>
    private static GlobalExceptionHandler CreateHandler(string environmentName, out CapturingLogger<GlobalExceptionHandler> logger)
    {
        logger = new CapturingLogger<GlobalExceptionHandler>();

        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);

        return new GlobalExceptionHandler(logger, environment);
    }

    /// <summary>
    /// A request context with a writable response body, standing in for one the exception handling middleware has just cleared.
    /// </summary>
    private static DefaultHttpContext CreateHttpContext()
    {
        DefaultHttpContext httpContext = new()
        {
            TraceIdentifier = TestCorrelationId,
        };

        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = "/player/forces";
        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }

    /// <summary>
    /// Reads the response back as the frontend would — parsed from JSON, by the property name on the wire.
    /// </summary>
    private static string[] ReadErrors(HttpContext httpContext)
    {
        httpContext.Response.Body.Seek(0, SeekOrigin.Begin);

        ErrorBody? body = JsonSerializer.Deserialize<ErrorBody>(httpContext.Response.Body, JsonSerializerOptions.Web);

        Assert.That(body, Is.Not.Null);
        Assert.That(body!.Errors, Is.Not.Null);

        return body.Errors!;
    }

    /// <summary>
    /// The wire shape of <c>IApiErrorResult</c>, declared here rather than reused so the test fails if the contract is quietly renamed.
    /// </summary>
    private sealed record ErrorBody(string[]? Errors);
}
