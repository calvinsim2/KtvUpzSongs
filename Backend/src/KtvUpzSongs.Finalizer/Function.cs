using Amazon.Lambda.Core;
using KtvUpzSongs.Core.Application.Services;
using KtvUpzSongs.Finalizer.DTOs;
using Microsoft.Extensions.DependencyInjection;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace KtvUpzSongs.Finalizer;

public class Function
{
    private readonly FinalizationService _finalization;

    public Function() : this(Bootstrapper.Services.GetRequiredService<FinalizationService>())
    {
    }

    public Function(FinalizationService finalization)
    {
        _finalization = finalization;
    }

    /// <summary>
    /// A simple function that takes a string and does a ToUpper
    /// </summary>
    /// <param name="request">The event from EventScheduler for the Lambda function handler to process.</param>
    /// <param name="context">The ILambdaContext that provides methods for logging and describing the Lambda environment.</param>
    /// <returns></returns>
    public async Task<string> FunctionHandler(FinalizeSessionRequest request,
                                              ILambdaContext context)
    {
        if (request is null ||
            !Guid.TryParseExact(request.SessionId, "N", out var sessionId))
        {
            throw new ArgumentException("A valid session ID is required.");
        }

        context.Logger.LogLine($"Finalizing session: {sessionId:N}");

        string result = await _finalization.FinalizeAsync(sessionId.ToString("N"));

        context.Logger.LogLine($"Finalization result: {result}");

        return result;
    }
}
