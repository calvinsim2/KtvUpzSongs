# KtvUpzSongs.Api

**The request-driven backend of KtvUpzSongs, built with AWS Lambda and .NET 10.**

The API Lambda handles HTTP requests from the Angular frontend through Amazon API Gateway. Its responsibilities include creating KTV sessions, generating participant IDs, accepting song nominations and votes, retrieving results, and scheduling automatic session finalization.

It is one of two independently deployed Lambda functions in the [KtvUpzSongs project](../../../README.md). The [Finalizer Lambda](../KtvUpzSongs.Finalizer/Readme.md) is responsible for closing expired sessions and persisting their final rankings.

## Features

- **HTTP API integration:** Processes API Gateway HTTP API v2 events through a single Lambda handler.
- **Session management:** Creates named sessions with a 15-minute voting period and returns session information.
- **Participant joining:** Generates a participant ID without requiring an account.
- **Song nomination and voting:** Accepts song titles and artiste names and records votes.
- **Server-side expiry enforcement:** Rejects nominations and votes when the session is no longer open or has expired.
- **Transactional consistency:** Records each vote and increments the corresponding song's vote count in a single DynamoDB transaction.
- **Duplicate vote prevention:** Restricts each participant ID to one vote per song per session.
- **Results retrieval:** Returns provisional or finalized top-three rankings according to the session status.
- **Event-driven scheduling:** Creates a one-time EventBridge schedule to invoke the Finalizer Lambda after expiry.
- **Centralized error handling:** Converts application exceptions into consistent JSON HTTP responses.

## Technology stack

| Technology | Purpose |
| --- | --- |
| C# / .NET 10 | Lambda handler and shared application logic |
| AWS Lambda | Serverless execution of API requests |
| Amazon API Gateway | HTTP API routing and Lambda proxy integration |
| Amazon DynamoDB | Session, song and vote persistence |
| Amazon EventBridge Scheduler | One-time finalization scheduling |
| AWS SDK for .NET | DynamoDB and Scheduler service clients |
| Microsoft.Extensions.DependencyInjection | Service registration and dependency injection |
| System.Text.Json | Request deserialization and JSON response serialization |
| AWS IAM / CloudWatch Logs | Execution permissions and operational diagnostics |

## Key components

The backend follows a Clean Architecture approach, separating the Lambda entry point from business logic and AWS infrastructure.

| Component | Responsibility |
| --- | --- |
| [Function.cs](Function.cs) | Accepts an `APIGatewayHttpApiV2ProxyRequest`, dispatches by `RouteKey`, and returns an `APIGatewayHttpApiV2ProxyResponse`. |
| [Bootstrapper.cs](Bootstrapper.cs) | Builds the reusable dependency injection container and registers the API-specific services. |
| [ApiHttp.cs](Helpers/ApiHttp.cs) | Parses JSON bodies and path parameters, handles Base64-encoded bodies, and standardizes HTTP responses. |
| [SessionService](../KtvUpzSongs.Core/Application/Services/SessionService.cs) | Creates sessions, retrieves session details, generates participant IDs, and requests a finalization schedule. |
| [SongService](../KtvUpzSongs.Core/Application/Services/SongService.cs) | Validates nominations and votes, reads songs, and retrieves rankings. |
| [DynamoDB repositories](../KtvUpzSongs.Infrastructure/DynamoDb/) | Implement session reads/writes, song queries and transactional voting. |
| [EventBridgeSessionScheduler](../KtvUpzSongs.Infrastructure/Scheduling/EventBridgeSessionScheduler.cs) | Creates the one-time schedule targeting the Finalizer Lambda. |

The [Core](../KtvUpzSongs.Core/) project contains domain models, application services, DTOs and repository interfaces. The [Infrastructure](../KtvUpzSongs.Infrastructure/) project provides their AWS-specific implementations. Both Lambda projects reuse these shared layers.

## How the API Lambda works

```mermaid
flowchart TD
    A["Angular frontend"] -->|"HTTP request"| B["Amazon API Gateway HTTP API"]
    B -->|"HTTP API v2 event"| C["Function.FunctionHandler"]
    C --> D{"RouteKey"}
    D -->|"GET /health"| H["Health response"]
    D -->|"Create, retrieve, join"| S["SessionService"]
    D -->|"Nominate, list, vote, results"| V["SongService"]
    S --> R["Session repository"]
    V --> R
    V --> Q["Song reader and voting repository"]
    R <-->|"Session records"| DB[("DynamoDB")]
    Q <-->|"Songs and votes"| DB
    S -->|"On session creation"| E["ISessionScheduler"]
    E -->|"Create one-time schedule"| EB["EventBridge Scheduler"]
    H --> O["ApiHttp: JSON HTTP response"]
    S --> O
    V --> O
    O -->|"Proxy response"| B
    B -->|"HTTP response"| A
```

The handler is responsible for routing and HTTP concerns; business rules are executed by application services rather than being embedded in the Lambda handler.

### Session creation and automatic scheduling

1. `POST /sessions` receives a session name and validates the input.
2. `SessionService.CreateAsync()` generates a GUID in the compact `N` format and calculates `ExpiresAt` as 15 minutes after creation.
3. The session is inserted into DynamoDB with status `OPEN`.
4. `ISessionScheduler.ScheduleFinalizationAsync()` creates a one-time schedule in the `ktvupzsongs` schedule group.
5. The API returns the created session with HTTP status `201 Created`.
6. When the scheduled time arrives, EventBridge invokes the separate Finalizer Lambda with the session ID.

The schedule time is rounded up to a minute boundary to avoid invoking the finalizer before the deadline. Session insertion and schedule creation are separate operations; a scheduling failure can leave a session record that needs reconciliation.

### Voting and concurrency control

```mermaid
flowchart TD
    A["POST vote request"] --> B["SongService: validate participant ID"]
    B --> T["DynamoDB transaction"]
    T --> C["Check session is OPEN and unexpired"]
    T --> D["Insert unique vote receipt if absent"]
    T --> E["Atomically increment existing song VoteCount"]
    C --> F{"All transaction conditions satisfied?"}
    D --> F
    E --> F
    F -->|"Yes"| G["Commit all operations"]
    F -->|"No"| H["Cancel transaction; no partial vote"]
    H --> I["Inspect session, song and vote receipt"]
    I --> J["Return relevant error or propagate unexpected failure"]
    G --> K["Vote recorded successfully"]
```

The transaction includes a session condition check, a conditional vote-receipt insertion and an atomic song counter increment. If any operation fails, no partial transaction is committed. A duplicate vote cannot increase the song's count.

The same principle is applied to song nomination: the session deadline and status are checked transactionally before the song is inserted.

## API endpoints

The handler dispatches using the route templates defined in API Gateway. The following table lists every supported route.

| Method | Route | Application method | Success |
| --- | --- | --- | --- |
| GET | `/health` | Handler directly | 200 |
| POST | `/sessions` | `SessionService.CreateAsync()` | 201 |
| GET | `/sessions/{id}` | `SessionService.GetAsync()` | 200 |
| POST | `/sessions/{id}/join` | `SessionService.JoinAsync()` | 200 |
| POST | `/sessions/{id}/songs` | `SongService.AddAsync()` | 201 |
| GET | `/sessions/{id}/songs` | `SongService.GetAsync()` | 200 |
| POST | `/sessions/{id}/songs/{songId}/vote` | `SongService.VoteAsync()` | 200 |
| GET | `/sessions/{id}/results` | `SongService.GetResultsAsync()` | 200 |

The health endpoint returns a simple `{"status":"Healthy"}` response; it is not a comprehensive DynamoDB or Scheduler health check.

### Example request bodies

**Create a session**

```json
{
  "sessionName": "Friday KTV"
}
```

**Nominate a song**

```json
{
  "songTitle": "稻香",
  "singerName": "周杰伦"
}
```

**Vote for a nominated song**

```json
{
  "participantId": "REPLACE_WITH_ID_FROM_JOIN_RESPONSE"
}
```

Joining does not require a request body. Use the session ID returned from creation, the participant ID returned from joining, and the song ID returned from nomination.

Session timestamps are Unix timestamps in seconds. Participant IDs are generated by the API and retained by the frontend; there is no dedicated participants table or account authentication.

### Results behavior

| Session state | Results endpoint behavior |
| --- | --- |
| `OPEN`, before expiry | HTTP 409 — voting is still in progress |
| `OPEN`, after expiry | HTTP 200 — provisional top-three ranking with `isFinal: false` |
| `FINALIZING` | HTTP 409 — results are being finalized |
| `CLOSED` | HTTP 200 — stored ranking with `isFinal: true` |

Ranking is calculated using the shared `SongRanking.GetTopThreeSongs()` helper: descending vote count, ascending creation timestamp, then ascending ordinal song ID.

### Error handling

| HTTP status | Meaning |
| --- | --- |
| 400 Bad Request | Invalid JSON, invalid path parameter or failed input validation |
| 404 Not Found | Unsupported route, missing session or missing song |
| 409 Conflict | Duplicate vote, expired session, or results not yet available |
| 500 Internal Server Error | Unexpected or internal application failure |

Errors are returned in a JSON object containing a `message` property. The handler logs the route, request ID and caught application/unexpected exceptions to aid troubleshooting.

## DynamoDB data model

| Default table name | Partition key | Sort key | API usage |
| --- | --- | --- | --- |
| `KtvUpzSongs-Sessions` | `SessionId` | — | Create/read metadata and validate write eligibility |
| `KtvUpzSongs-Songs` | `SessionId` | `SongId` | Insert, query and update vote counts |
| `KtvUpzSongs-Votes` | `SessionId` | `VoteId` | Store and check unique vote receipts |

The keys are strings. Song queries are scoped to the session, paginated and use strongly consistent reads.

## Configuration and deployment

### Prerequisites

- .NET 10 SDK
- Configured AWS CLI credentials or another authorized deployment identity
- Amazon.Lambda.Tools (or AWS Toolkit for Visual Studio)
- Three DynamoDB tables with the required keys
- A deployed Finalizer Lambda, Scheduler execution role, and schedule group named `ktvupzsongs`

### Lambda environment variables

| Variable | Default / requirement |
| --- | --- |
| `SESSIONS_TABLE` | `KtvUpzSongs-Sessions` |
| `SONGS_TABLE` | `KtvUpzSongs-Songs` |
| `VOTES_TABLE` | `KtvUpzSongs-Votes` |
| `FINALIZER_LAMBDA_ARN` | Required — target Finalizer Lambda ARN |
| `SCHEDULER_ROLE_ARN` | Required — role assumed by EventBridge Scheduler |

The API execution role needs DynamoDB access for the operations above, permission to create schedules in the intended group, permission to pass the specified Scheduler role, and CloudWatch logging permissions. The Scheduler role must separately be able to invoke the Finalizer Lambda. Scope all permissions to the intended resources.

### Build and deploy

From the repository root:

```bash
dotnet build Backend/src/KtvUpzSongs.Api/KtvUpzSongs.Api.csproj -c Release
```

Install the Lambda CLI tool if it is not already installed:

```bash
dotnet tool install -g Amazon.Lambda.Tools
```

Deploy from the API project directory using the intended function name, AWS profile, region and execution role:

```bash
cd Backend/src/KtvUpzSongs.Api
dotnet lambda deploy-function YOUR_API_FUNCTION_NAME
```

The project's [aws-lambda-tools-defaults.json](aws-lambda-tools-defaults.json) specifies the following deployment defaults (deployed settings may differ):

| Setting | Default |
| --- | --- |
| Runtime | `dotnet10` |
| Architecture | `x86_64` |
| Configuration | Release |
| Memory | 512 MB |
| Timeout | 30 seconds |
| Handler | `KtvUpzSongs.Api::KtvUpzSongs.Api.Function::FunctionHandler` |

After deployment, configure API Gateway with the eight routes listed above, HTTP API payload format v2.0, the Lambda integration/invocation permissions, and the CORS settings required by the Angular frontend.

## Testing and troubleshooting

Use a separate test environment where possible, since create, nominate and vote requests write real data and session creation also creates a schedule.

1. Verify `GET /health`.
2. Create a session and confirm the DynamoDB session record and EventBridge schedule.
3. Join the session and retain the participant ID.
4. Nominate a song and vote for it; verify the vote receipt and updated vote count.
5. Repeat the same vote; expect HTTP 409 and an unchanged count.
6. After expiry, attempt another nomination or vote; expect rejection.
7. Verify the Finalizer Lambda ultimately closes the session and the results endpoint returns the stored ranking.

For direct Lambda testing, supply an API Gateway v2 event rather than just the JSON request body. A minimal health test event containing the route key is:

```json
{
  "version": "2.0",
  "routeKey": "GET /health"
}
```

For routes with IDs, include the appropriate `pathParameters`, and for body-based routes include the serialized JSON in `body`. Review the CloudWatch log group for the deployed function when requests fail.

## Limitations and future improvements

- Participant IDs are not authenticated identities; duplicate protection applies to the ID, not a verified person.
- Session and schedule creation are not atomic, so a reconciliation process would improve reliability.
- Additional request throttling, error-message sanitization, integration tests and infrastructure-as-code deployment would strengthen the application before wider public use.

## Related documentation

- [KtvUpzSongs project overview](../../../README.md)
- [Finalizer Lambda](../KtvUpzSongs.Finalizer/Readme.md)
- [API Gateway documentation and flow diagrams](../../../Documents/API-Gateway-related/)
- [DynamoDB documentation](../../../Documents/DynamoDB-related/)
- [Lambda documentation](../../../Documents/Lambda-Related/)
- [EventBridge documentation](../../../Documents/EventBridge-related/)
