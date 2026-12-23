# KtvUpzSongs.Finalizer

**The event-driven session finalization backend of KtvUpzSongs, built with AWS Lambda and .NET 10.**

The Finalizer Lambda is responsible for closing expired KTV sessions, determining the three most-voted songs, and persisting the final results in Amazon DynamoDB. It is invoked automatically by a one-time EventBridge schedule created during session creation.

Unlike the [API Lambda](../KtvUpzSongs.Api/Readme.md), which handles interactive HTTP requests, the Finalizer Lambda performs asynchronous background processing. Session closure does not depend on participants keeping their browsers open.

## Features

- **Scheduled invocation:** Receives a session ID from EventBridge Scheduler after the voting deadline.
- **Server-side expiry validation:** Prevents a session from being finalized prematurely.
- **Deterministic ranking:** Selects the top three nominated songs using vote count and stable tie-breaking rules.
- **Persistent results:** Stores the ranked songs, closure timestamp and final session status in DynamoDB.
- **Optimistic concurrency control:** Uses conditional updates to control session-state transitions.
- **Idempotent execution:** Repeated invocations cannot overwrite completed results.
- **Retry-safe recovery:** An interrupted session in the `FINALIZING` state can be processed again.

## Technology stack

| Technology | Purpose |
| --- | --- |
| C# / .NET 10 | Lambda handler and shared finalization business logic |
| AWS Lambda | Execute background finalization |
| Amazon EventBridge Scheduler | Invoke the function after session expiry |
| Amazon DynamoDB | Retrieve session/song records and persist results |
| AWS SDK for .NET | DynamoDB queries and conditional updates |
| Microsoft.Extensions.DependencyInjection | Compose the finalizer's dependencies |
| System.Text.Json | Deserialize the finalization event |
| AWS IAM / CloudWatch Logs | Execution permissions and operational diagnostics |

## Key components

| Component | Responsibility |
| --- | --- |
| [Function.cs](Function.cs) | Validates the incoming session ID, invokes the service, logs and returns the outcome. |
| [FinalizeSessionRequest](DTOs/FinalizeSessionRequest.cs) | Defines the event payload containing `sessionId`. |
| [Bootstrapper.cs](Bootstrapper.cs) | Registers DynamoDB infrastructure, the finalization repository and `FinalizationService`. |
| [FinalizationService](../KtvUpzSongs.Core/Application/Services/FinalizationService.cs) | Orchestrates expiry validation, state transitions, ranking and result persistence. |
| [DynamoDbSessionRepository](../KtvUpzSongs.Infrastructure/DynamoDb/DynamoDbSessionRepository.cs) | Reads the session's current state using a strongly consistent read. |
| [DynamoDbSongReader](../KtvUpzSongs.Infrastructure/DynamoDb/DynamoDbSongReader.cs) | Queries all nominated songs for the session using strongly consistent, paginated reads. |
| [DynamoDbFinalizationRepository](../KtvUpzSongs.Infrastructure/DynamoDb/DynamoDbFinalizationRepository.cs) | Performs conditional DynamoDB updates and persists the ranked results. |

The finalizer also reuses the shared `SongRanking.GetTopThreeSongs()` helper from the Core project. It registers only the services needed for finalization, not the voting infrastructure or the Scheduler client.

## How the Finalizer Lambda works

### High-level data flow

```mermaid
flowchart TD
    A["API Lambda creates session and schedule"] --> B["EventBridge Scheduler"]
    B -->|"At scheduled time: sessionId"| C["Finalizer Function.FunctionHandler"]
    C -->|"Validate session ID"| D["FinalizationService.FinalizeAsync"]
    D -->|"Read current session"| S["DynamoDbSessionRepository"]
    S <--> DB[("DynamoDB Sessions table")]
    D -->|"Conditional state updates"| F["DynamoDbFinalizationRepository"]
    F <--> DB
    D -->|"Read nominated songs"| R["DynamoDbSongReader"]
    R <--> DS[("DynamoDB Songs table")]
    R --> D
    D -->|"Rank all songs"| K["SongRanking.GetTopThreeSongs"]
    K -->|"Top three songs"| D
    D -->|"Persist ranking, closure time and CLOSED status"| F
    D -->|"Outcome"| C
    C --> L["CloudWatch invocation logs"]
```

The API Lambda creates the one-time schedule; the Finalizer Lambda is the scheduled target. The finalizer does not create schedules itself, expose an HTTP API, or send results directly to the browser. The frontend obtains the stored results through the API Lambda.

### Session-state transitions

```mermaid
stateDiagram-v2
    [*] --> OPEN
    OPEN --> FINALIZING: Conditional update only after expiry
    FINALIZING --> FINALIZING: Retry resumes interrupted work
    FINALIZING --> CLOSED: Conditional update saves TopSongs and ClosedAt
    CLOSED --> [*]
```

A session can remain `OPEN` for a short period after its expiry while waiting for the scheduler. The API Lambda independently checks the deadline and prevents additional nominations and votes during that interval.

### Finalization decision flow

```mermaid
flowchart TD
    A["FinalizeAsync(sessionId)"] --> B["Read current session"]
    B --> C{"Session exists?"}
    C -->|"No"| N["Return SessionNotFound"]
    C -->|"Yes"| D{"Already CLOSED?"}
    D -->|"Yes"| Y["Return AlreadyClosed"]
    D -->|"No"| E{"Status OPEN?"}
    E -->|"Yes"| G{"Deadline reached?"}
    G -->|"No"| P["Return SessionNotExpired"]
    G -->|"Yes"| H["Try conditional OPEN to FINALIZING update"]
    H --> J["Re-read latest session"]
    E -->|"No"| K{"Status FINALIZING?"}
    J --> M{"Already CLOSED?"}
    M -->|"Yes"| Y
    M -->|"No"| K
    K -->|"No"| X["Throw unexpected-state exception"]
    K -->|"Yes"| Q["Query all songs and rank top three"]
    Q --> W["Try conditional FINALIZING to CLOSED update"]
    W --> V{"Update succeeded?"}
    V -->|"Yes"| Z["Return Finalized"]
    V -->|"No"| R["Re-read session"]
    R --> I{"Now CLOSED?"}
    I -->|"Yes"| Y
    I -->|"No"| X
```

### How songs are ranked

The shared ranking helper sorts songs using these rules:

1. Highest vote count first.
2. For equal vote counts, earliest creation timestamp first.
3. If both values match, ascending song ID using ordinal comparison.

Only the first three songs are retained, or fewer when fewer than three songs were nominated. An empty session can be closed with an empty ranking.

## Concurrency control and idempotency

Multiple invocations may attempt to finalize the same session. The implementation uses conditional DynamoDB writes and re-reads the current state instead of relying on an in-memory lock.

| Operation | DynamoDB condition | Effect |
| --- | --- | --- |
| Begin finalization | `Status = OPEN AND ExpiresAt <= now` | Transition to `FINALIZING` only after the deadline |
| Complete finalization | `Status = FINALIZING` | Atomically save `TopSongs`, `ClosedAt` and `Status = CLOSED` |

### Three key software engineering concepts

1. **Optimistic concurrency control:** The database enforces the expected state as part of each update. Competing invocations cannot both apply the same state transition successfully.
2. **Idempotency:** Subsequent invocations for an already closed session return `AlreadyClosed` without replacing the stored results.
3. **Recoverability:** If execution fails after entering `FINALIZING`, a subsequent invocation can read the songs and attempt to complete the session.

The `FINALIZING` status is not an exclusive processing lock. More than one invocation may calculate the ranking concurrently, but the conditional completion update allows only one to persist the closed-session snapshot. Unexpected failures are propagated rather than silently treated as successful finalization.

## Event contract

The function receives a JSON payload directly from EventBridge Scheduler or an authorized direct Lambda invocation. It does not accept API Gateway proxy events.

Example test event (replace the example ID with an existing test session ID):

```json
{
  "sessionId": "9c2f171e9d014bc49d79c15ba16e7b8e"
}
```

The session ID must be a GUID in the 32-character, no-hyphens `N` format. Missing or invalid IDs cause an `ArgumentException`.

| Returned value | Meaning |
| --- | --- |
| `Finalized` | The final ranking was successfully persisted. |
| `AlreadyClosed` | The session was already finalized, possibly by another invocation. |
| `SessionNotExpired` | The session is still within its voting period. |
| `SessionNotFound` | No matching session exists. |

These are string outcomes returned by the Lambda function, not HTTP status codes. Unexpected database or state errors can cause the invocation to fail.

## EventBridge Scheduler integration

When the API Lambda creates a session, its shared infrastructure schedules a single invocation of the finalizer:

| Setting | Configuration in `EventBridgeSessionScheduler` |
| --- | --- |
| Schedule group | `ktvupzsongs` |
| Schedule name | `finalize-{sessionId}` |
| Schedule expression | One-time `at(...)` expression, in UTC |
| Target input | JSON object containing `sessionId` |
| Scheduled time | Session expiry rounded up to the next minute boundary (unchanged if already aligned) |
| Flexible time window | Off |
| Action after completion | Delete schedule |
| Scheduler target delivery retry policy | Maximum 3 retries; maximum event age 3,600 seconds |

See [EventBridgeSessionScheduler.cs](../KtvUpzSongs.Infrastructure/Scheduling/EventBridgeSessionScheduler.cs) for the schedule creation logic.

The delivery retry configuration does not by itself guarantee recovery from every application-level failure. The Lambda's own asynchronous invocation/error handling and monitoring should also be configured appropriately. Consequently, finalization is not guaranteed to happen at the exact expiry second.

## DynamoDB persistence

| Default table name | Key | Finalizer usage |
| --- | --- | --- |
| `KtvUpzSongs-Sessions` | `SessionId` | Read current state and conditionally update status and results |
| `KtvUpzSongs-Songs` | `SessionId` + `SongId` | Query nominated songs and their vote counts |

The final results are stored on the existing session item as a DynamoDB list of song maps in `TopSongs`. Each map contains `SongId`, `SongTitle`, `SingerName`, `VoteCount` and `CreatedAt`.

The completion update atomically writes the list together with `ClosedAt` (Unix timestamp in seconds) and `Status = CLOSED`. The Votes table is not read or modified by the finalizer.

## Configuration and deployment

### Prerequisites

- .NET 10 SDK
- Configured AWS CLI credentials or another authorized deployment identity
- Amazon.Lambda.Tools (or AWS Toolkit for Visual Studio)
- DynamoDB Sessions and Songs tables with the required keys
- A dedicated Lambda execution role

### Lambda environment variables

| Variable | Default |
| --- | --- |
| `SESSIONS_TABLE` | `KtvUpzSongs-Sessions` |
| `SONGS_TABLE` | `KtvUpzSongs-Songs` |

The shared table configuration also supports `VOTES_TABLE`, but the Finalizer Lambda has no dependency on vote-receipt data. It does not require the API Lambda's `FINALIZER_LAMBDA_ARN` or `SCHEDULER_ROLE_ARN` settings.

The finalizer's execution role needs `dynamodb:GetItem` and `dynamodb:UpdateItem` on the Sessions table, `dynamodb:Query` on the Songs table and CloudWatch logging permissions. A separate Scheduler execution role needs permission to invoke the intended Finalizer Lambda target.

### Build and deploy

From the repository root:

```bash
dotnet build Backend/src/KtvUpzSongs.Finalizer/KtvUpzSongs.Finalizer.csproj -c Release
```

If the Lambda CLI tool is not installed:

```bash
dotnet tool install -g Amazon.Lambda.Tools
```

Deploy from the project directory using the appropriate function name, AWS profile, region and execution role:

```bash
cd Backend/src/KtvUpzSongs.Finalizer
dotnet lambda deploy-function YOUR_FINALIZER_FUNCTION_NAME
```

The project's [aws-lambda-tools-defaults.json](aws-lambda-tools-defaults.json) specifies these deployment defaults (deployed settings may differ):

| Setting | Default |
| --- | --- |
| Runtime | `dotnet10` |
| Architecture | `x86_64` |
| Configuration | Release |
| Memory | 512 MB |
| Timeout | 30 seconds |
| Handler | `KtvUpzSongs.Finalizer::KtvUpzSongs.Finalizer.Function::FunctionHandler` |

After deployment, configure the API Lambda with the correct `FINALIZER_LAMBDA_ARN` and `SCHEDULER_ROLE_ARN`, and ensure the `ktvupzsongs` Scheduler group exists.

## Testing and monitoring

Test with disposable sessions in a separate environment where possible: successfully invoking the finalizer closes the session and persists its ranking.

| Test scenario | Expected outcome |
| --- | --- |
| Unknown valid session ID | `SessionNotFound` |
| Open, unexpired session | `SessionNotExpired`; no state change |
| Expired, open session | `Finalized`; status becomes `CLOSED` |
| Interrupted session already in `FINALIZING` | A later invocation can complete finalization |
| Previously closed session | `AlreadyClosed`; persisted ranking is unchanged |
| Concurrent invocations on the same expired session | Only one conditional completion update succeeds |
| Missing or invalid session ID | Invocation fails validation |

For end-to-end testing, create a test session through the API, nominate songs with different vote counts, wait for expiry, then verify the schedule invocation, persisted `TopSongs`, `ClosedAt`, and `CLOSED` status. Retrieve the results through the API and verify `isFinal: true`.

Monitor the Lambda's CloudWatch logs for the session ID, finalization outcome and unexpected errors.

## Limitations and future improvements

- Finalization relies on successful scheduled delivery and processing; a reconciliation process could detect and recover sessions that remain expired or stuck in `FINALIZING`.
- Alarm and failure-destination configuration, automated concurrency tests and infrastructure-as-code deployment would make the workflow more observable and resilient.
- All songs for a session are loaded and ranked in memory; larger voting sessions may require additional scaling considerations.

## Related documentation

- [KtvUpzSongs project overview](../../../README.md)
- [API Lambda](../KtvUpzSongs.Api/Readme.md)
- [Lambda documentation and flow diagrams](../../../Documents/Lambda-Related/)
- [EventBridge documentation](../../../Documents/EventBridge-related/)
- [DynamoDB documentation](../../../Documents/DynamoDB-related/)
