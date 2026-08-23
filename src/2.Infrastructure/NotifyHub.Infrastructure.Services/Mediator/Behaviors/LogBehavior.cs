using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace NotifyHub.Infrastructure.Services.Mediator.Behaviors;

public class LogBehavior<TRequest, TResponse>(ILogger<LogBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        logger.LogInformation("Processing request of type {requestName}", typeof(TRequest).Name);

        var response = await next();

        stopwatch.Stop();
        logger.LogInformation("Completed handling request of {requestName} took {elapsedTime}ms, response type: {responseName}",
            typeof(TRequest).Name,
            stopwatch.ElapsedMilliseconds,
            typeof(TResponse).Name);

        return response;
    }
}