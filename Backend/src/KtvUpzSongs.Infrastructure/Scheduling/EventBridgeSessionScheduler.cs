using Amazon.Scheduler;
using Amazon.Scheduler.Model;
using KtvUpzSongs.Core.Application.Abstractions;
using System.Globalization;
using System.Text.Json;

namespace KtvUpzSongs.Infrastructure.Scheduling
{
    public sealed class EventBridgeSessionScheduler(IAmazonScheduler scheduler,
                                                    string finalizerLambdaArn,
                                                    string schedulerRoleArn) : ISessionScheduler
    {
        public async Task ScheduleFinalizationAsync(string sessionId,
                                                    long expiresAt,
                                                    CancellationToken ct = default)
        {
            // Round up to a minute boundary to avoid scheduling before the session expires.
            long scheduledAt = (expiresAt + 59) / 60 * 60;

            string timestamp = DateTimeOffset.FromUnixTimeSeconds(scheduledAt)
                                             .UtcDateTime
                                             .ToString("yyyy-MM-dd'T'HH:mm:ss",
                                                       CultureInfo.InvariantCulture);

            CreateScheduleRequest request = new CreateScheduleRequest
            {
                Name = $"finalize-{sessionId}",

                GroupName = "ktvupzsongs",

                ClientToken = sessionId,

                ScheduleExpression = $"at({timestamp})",

                ScheduleExpressionTimezone = "UTC",

                FlexibleTimeWindow = new FlexibleTimeWindow
                {
                    Mode = FlexibleTimeWindowMode.OFF
                },

                ActionAfterCompletion = ActionAfterCompletion.DELETE,

                Target = new Target
                {
                    Arn = finalizerLambdaArn,

                    RoleArn = schedulerRoleArn,

                    Input = JsonSerializer.Serialize(new
                    {
                        sessionId
                    }),

                    RetryPolicy = new RetryPolicy
                    {
                        MaximumEventAgeInSeconds = 3600,
                        MaximumRetryAttempts = 3
                    }
                }
            };

            await scheduler.CreateScheduleAsync(request, ct);
        }
    }
}
