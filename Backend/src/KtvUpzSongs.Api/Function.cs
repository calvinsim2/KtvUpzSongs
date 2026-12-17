using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using KtvUpzSongs.Api.Helpers;
using KtvUpzSongs.Core.Application.DTOs;
using KtvUpzSongs.Core.Application.Exceptions;
using KtvUpzSongs.Core.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace KtvUpzSongs.Api;

public class Function
{
    private readonly SessionService _sessions;
    private readonly SongService _songs;

    // Lambda's class handler is activated through this parameterless constructor.
    public Function() : this(
        Bootstrapper.Services.GetRequiredService<SessionService>(),
        Bootstrapper.Services.GetRequiredService<SongService>())
    {
    }

    // Constructor injection also permits unit testing without the static container.
    public Function(SessionService sessions, SongService songs)
    {
        _sessions = sessions;
        _songs = songs;
    }

    /// <summary>
    /// A simple function that takes a string and does a ToUpper
    /// </summary>
    /// <param name="request">The event from APIGateway for the Lambda function handler to process.</param>
    /// <param name="context">The ILambdaContext that provides methods for logging and describing the Lambda environment.</param>
    /// <returns></returns>
    public async Task<APIGatewayHttpApiV2ProxyResponse> FunctionHandler(APIGatewayHttpApiV2ProxyRequest request, 
                                                                        ILambdaContext context)
    {
        context.Logger.LogLine($"Route: {request.RouteKey}, RequestId: {context.AwsRequestId}");

        try
        {
            return request.RouteKey switch
            {
                "GET /health" => ApiHttp.Respond(200, new
                {
                    status = "Healthy"
                }),

                "POST /sessions" => ApiHttp.Respond(201,
                    await _sessions.CreateAsync(ApiHttp.ReadBody<CreateSessionRequest>(request))),

                "GET /sessions/{id}" => ApiHttp.Respond(200,
                    await _sessions.GetAsync(ApiHttp.Path(request, "id"))),

                "POST /sessions/{id}/join" => ApiHttp.Respond(200,
                    await _sessions.JoinAsync(ApiHttp.Path(request, "id"))),

                "POST /sessions/{id}/songs" => ApiHttp.Respond(201,
                    await _songs.AddAsync(ApiHttp.Path(request, "id"),
                                          ApiHttp.ReadBody<AddSongRequest>(request))),

                "GET /sessions/{id}/songs" => ApiHttp.Respond(200,
                    await _songs.GetAsync(ApiHttp.Path(request, "id"))),

                "POST /sessions/{id}/songs/{songId}/vote" =>
                    ApiHttp.Respond(200,
                        await _songs.VoteAsync(ApiHttp.Path(request, "id"),
                                               ApiHttp.Path(request, "songId"),
                                               ApiHttp.ReadBody<VoteRequest>(request))),

                "GET /sessions/{id}/results" => ApiHttp.Respond(200,
                    await _songs.GetResultsAsync(ApiHttp.Path(request, "id"))),

                _ => ApiHttp.Error(404, "Route not found.")
            };
        }
        catch (JsonException)
        {
            return ApiHttp.Error(400, "Invalid JSON request body.");
        }
        catch (AppException ex)
        {
            context.Logger.LogLine(ex.ToString());
            return ApiHttp.FromException(ex);
        }
        catch (Exception ex)
        {
            context.Logger.LogLine(ex.ToString());
            return ApiHttp.Error(500, "An unexpected error occurred.");
        }
    }
}
