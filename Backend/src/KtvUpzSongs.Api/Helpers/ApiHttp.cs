using Amazon.Lambda.APIGatewayEvents;
using KtvUpzSongs.Core.Application.Exceptions;
using System.Text;
using System.Text.Json;

namespace KtvUpzSongs.Api.Helpers;

internal static class ApiHttp
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    internal static APIGatewayHttpApiV2ProxyResponse Respond(int statusCode, object data)
    {
        return new()
        {
            StatusCode = statusCode,
            Headers = new Dictionary<string, string> { ["Content-Type"] = "application/json" },
            Body = JsonSerializer.Serialize(data, JsonOptions)
        };
    }

    internal static APIGatewayHttpApiV2ProxyResponse Error(int statusCode, string message)
    {
        return Respond(statusCode, new { message });
    }

    internal static APIGatewayHttpApiV2ProxyResponse FromException(AppException ex)
    {
        int errorCode = ex.Error switch
        {
            AppError.Validation => 400,
            AppError.NotFound => 404,
            AppError.Conflict => 409,
            _ => 500
        };

        return Error(errorCode, ex.Message);
    }

    internal static T ReadBody<T>(APIGatewayHttpApiV2ProxyRequest request)
        where T : class
    {
        var body = request.Body ?? "";

        if (request.IsBase64Encoded)
        {
            try
            {
                body = Encoding.UTF8.GetString(Convert.FromBase64String(body));
            }
            catch (FormatException ex)
            {
                throw new JsonException("Invalid encoded body.", ex);
            }
        }

        return JsonSerializer.Deserialize<T>(body, JsonOptions) ?? 
                throw new JsonException("Request body is required.");
    }

    internal static string Path(APIGatewayHttpApiV2ProxyRequest request, string key)
    {
        if (request.PathParameters is null || 
            !request.PathParameters.TryGetValue(key, out var value) || 
            string.IsNullOrWhiteSpace(value) || 
            value.Length > 128)
        {
            throw new AppException(AppError.Validation, $"Invalid path parameter: {key}.");
        }

        return value;
    }
}
