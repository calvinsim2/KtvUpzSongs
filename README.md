# KtvUpzSongs

**Nominate songs together. Vote for your favourites. Let the group decide what to sing.**

KtvUpzSongs is a serverless karaoke song nomination and voting web application developed using Angular, C# (.NET 10) and Amazon Web Services (AWS). It allows a group of friends to create a shared KTV session, nominate songs and their respective artistes, vote for their preferred songs, and discover the top three most-voted songs when voting ends.

The application is designed for mobile browsers, so participants can join a session using a shared link without installing a dedicated mobile application.

[**Try KtvUpzSongs**](https://main.d1ksu8yoe4kl05.amplifyapp.com/)

> **Project status:** Personal learning project exploring AWS serverless application development, event-driven architecture and the practical integration of cloud services.

## Table of contents

- [Motivation](#motivation)
- [Features](#features)
- [Technology stack](#technology-stack)
- [Key components](#key-components)
- [How the application works](#how-the-application-works)
- [Data model](#data-model)
- [API endpoints](#api-endpoints)
- [Repository structure](#repository-structure)
- [Prerequisites](#prerequisites)
- [Getting started: local development](#getting-started-local-development)
- [AWS deployment overview](#aws-deployment-overview)
- [Security and concurrency](#security-and-concurrency)
- [Limitations and future improvements](#limitations-and-future-improvements)
- [Contributors](#contributors)

## Motivation

KtvUpzSongs was developed with two objectives in mind:

1. **Gain hands-on experience with AWS.** Rather than studying individual AWS services in isolation, the project provides an opportunity to integrate AWS Lambda, Amazon API Gateway, Amazon DynamoDB, Amazon EventBridge Scheduler, IAM and AWS Amplify Hosting into a functioning end-to-end serverless application.
2. **Make song selection during karaoke outings more interactive.** Choosing songs in a group can be spontaneous and sometimes indecisive. A simple nomination and voting system gives everyone a chance to suggest songs and helps the group decide what to sing in a fun, collaborative manner.

The project also explores how familiar .NET software engineering principles, including dependency injection, separation of concerns, transactional consistency and idempotency, can be applied in a distributed cloud environment.

## Features

- **Session creation:** Create a named KTV session with a unique, shareable URL and a 15-minute nomination and voting period.
- **Easy participation:** Join a session without creating a user account. A generated participant ID is retained in the browser's local storage for the session.
- **Song nomination:** Submit a song title and the name of its singer or artiste.
- **Song voting:** Vote for preferred songs, with duplicate votes from the same participant for the same song prevented at the database level.
- **Countdown:** Display the remaining session time using the server-provided expiry timestamp.
- **Periodic updates:** Refresh session information through RxJS polling at 10-second intervals.
- **Automatic finalization:** Trigger a dedicated Lambda function through EventBridge Scheduler after the session expires.
- **Top three results:** Rank nominated songs by vote count and persist the final results.
- **Responsive interface:** Support both mobile and desktop browsers with responsive CSS, reactive forms and validation feedback.

## Technology stack

| Component | Technology | Purpose |
| --- | --- | --- |
| Frontend | Angular 22, TypeScript 6, HTML, CSS | Responsive single-page application and user interaction |
| Frontend state and asynchronous operations | Angular Signals, Reactive Forms, RxJS 7.8 | State management, input validation, countdowns and polling |
| Backend | C#, .NET 10, AWS SDK for .NET | Application logic and AWS service integration |
| API | Amazon API Gateway (HTTP API) | Route HTTP requests to the API Lambda |
| Serverless compute | AWS Lambda | Execute session, nomination, voting and finalization logic |
| Database | Amazon DynamoDB | Store sessions, nominated songs and vote records |
| Event-driven processing | Amazon EventBridge Scheduler | Schedule a one-time finalization invocation for each session |
| Access management | AWS IAM | Control permissions between AWS services |
| Hosting and delivery | AWS Amplify Hosting, GitHub | Build and publish the Angular frontend |
| Monitoring | Amazon CloudWatch Logs | Inspect Lambda request and error logs |
| Development tools | Visual Studio, Visual Studio Code, Postman, Git | Backend and frontend development, API testing and version control |

## Key components

### 1. Angular frontend — the user interface

The Angular single-page application provides a home page for creating sessions and a session page for joining, nominating songs, voting and viewing results.

Angular Signals represent application state, Reactive Forms handle user input, and RxJS handles periodic refreshes, countdown updates and asynchronous HTTP requests. The participant store uses browser local storage to retain the participant ID for each session.

The production frontend is hosted through AWS Amplify Hosting.

### 2. API Gateway and API Lambda — request handling

Amazon API Gateway exposes HTTP endpoints that map to the `KtvUpzSongs.Api` Lambda function. The Lambda receives an HTTP API v2 event and dispatches requests based on the route key.

The Lambda delegates session and song operations to the corresponding application services. DynamoDB interactions and EventBridge scheduling are implemented behind interfaces in the infrastructure layer.

### 3. DynamoDB — application persistence

DynamoDB stores session metadata, nominated songs, vote counts and vote receipts in three tables. Transactional writes validate the session's status and deadline before mutations are accepted.

Voting uses a transaction to create a unique vote receipt and increment the nominated song's vote count together. This avoids recording a vote without updating the count, or updating the count without recording the vote.

### 4. EventBridge Scheduler — time-based orchestration

When a new session is created, the API Lambda stores the session and creates a one-time schedule through EventBridge Scheduler.

The schedule targets the Finalizer Lambda, passes the session ID as its input and is configured for automatic deletion after completion. The configured scheduled time is rounded up to a minute boundary to avoid triggering before expiry.

This removes the dependency on a participant keeping their browser open for a session to be finalized.

### 5. Finalizer Lambda — session closure and ranking

`KtvUpzSongs.Finalizer` is a dedicated Lambda function responsible for finalizing expired sessions.

The finalization service checks the session deadline, transitions the session from `OPEN` to `FINALIZING`, reads the nominated songs and calculates the top three. The final ranking and closing timestamp are then saved together with the `CLOSED` status.

Conditional writes make this process idempotent, so retries or overlapping invocations cannot overwrite a successfully finalized session.

### 6. AWS Amplify Hosting — frontend delivery

Amplify is connected to the GitHub repository and builds the Angular application using the root `amplify.yml` configuration. The generated static assets are hosted and delivered to participants over HTTPS.

When automatic builds are enabled, changes pushed to the connected branch can trigger a new frontend build and deployment.

## How the application works

### High-level application flow

```mermaid
flowchart TD
    U["KTV participants<br/>Mobile or desktop browser"]
    A["Angular frontend<br/>AWS Amplify Hosting"]
    G["Amazon API Gateway<br/>HTTP API"]
    L["API Lambda<br/>SessionService / SongService"]
    D[("Amazon DynamoDB<br/>Sessions · Songs · Votes")]
    E["EventBridge Scheduler<br/>One-time schedule"]
    F["Finalizer Lambda<br/>FinalizationService"]

    U -->|"Create, join, nominate, vote"| A
    A -->|"HTTP requests / periodic polling"| G
    G -->|"Route HTTP API v2 events"| L
    L <-->|"Read and write application data"| D
    L -->|"Create schedule on session creation"| E
    E -->|"Invoke after expiry with session ID"| F
    F <-->|"Read songs and persist final top 3"| D
    L -->|"Session, songs and results"| G
    G -->|"JSON responses"| A
    A -->|"Display countdown, votes and results"| U
```

The API Lambda handles interactive requests while the Finalizer Lambda handles asynchronous session closure. DynamoDB is the shared source of application state.

### Session lifecycle

```mermaid
flowchart TD
    A["Create a KTV session"] --> B["OPEN<br/>Share the session link"]
    B --> C["Participants join, nominate songs and vote"]
    C --> D{"15-minute deadline reached?"}
    D -->|"No"| C
    D -->|"Yes"| E["Stop accepting nominations and votes"]
    E --> F["EventBridge invokes Finalizer Lambda"]
    F --> G["FINALIZING"]
    G --> H["Calculate and persist the top three songs"]
    H --> I["CLOSED"]
    I --> J["Display finalized results"]
```

The backend enforces the expiry timestamp even if EventBridge has not yet invoked the finalizer. The client countdown is therefore not the authority for deciding whether a write is accepted.

### How songs are ranked

The shared `SongRanking.GetTopThreeSongs()` helper applies the following ordering rules:

1. Highest vote count first.
2. For equal vote counts, earliest nomination timestamp first.
3. If those are also equal, order by song ID using ordinal comparison.

The first three songs (or fewer if fewer songs were nominated) form the final ranking. The results endpoint may return a provisional ranking after the deadline while the session is still `OPEN`; it returns a conflict during `FINALIZING` and the stored final ranking once the session is `CLOSED`.

For more detailed component-specific diagrams and technical notes, refer to the [Documents directory](Documents/), which includes separate documentation for DynamoDB, Lambda, EventBridge and API Gateway.

## Data model

All three DynamoDB tables use string keys.

| Table (default name) | Partition key | Sort key | Purpose |
| --- | --- | --- | --- |
| `KtvUpzSongs-Sessions` | `SessionId` | — | Session name, timestamps, status and finalized top songs |
| `KtvUpzSongs-Songs` | `SessionId` | `SongId` | Nominated song titles, artiste names, vote counts and timestamps |
| `KtvUpzSongs-Votes` | `SessionId` | `VoteId` | Unique vote receipts associated with a song and participant |

A session progresses through three statuses: `OPEN`, `FINALIZING` and `CLOSED`. Its expiry timestamp determines whether new nominations and votes can be accepted.

Participant IDs are generated on joining and stored on the client; the current implementation does not maintain a separate participants table or authenticated user accounts.

## API endpoints

All endpoints are handled by the API Lambda through API Gateway.

| Method | Endpoint | Purpose |
| --- | --- | --- |
| GET | `/health` | Check API availability |
| POST | `/sessions` | Create a new session |
| GET | `/sessions/{id}` | Retrieve session metadata and status |
| POST | `/sessions/{id}/join` | Obtain a participant ID |
| POST | `/sessions/{id}/songs` | Nominate a song |
| GET | `/sessions/{id}/songs` | Retrieve nominated songs |
| POST | `/sessions/{id}/songs/{songId}/vote` | Record a vote |
| GET | `/sessions/{id}/results` | Retrieve the top-three ranking |

## Repository structure

The project uses a monorepo to keep the frontend, backend and supporting documentation together.

```text
KtvUpzSongs/
├── Backend/
│   ├── KtvUpzSongs.slnx
│   └── src/
│       ├── KtvUpzSongs.Api/
│       ├── KtvUpzSongs.Core/
│       ├── KtvUpzSongs.Finalizer/
│       └── KtvUpzSongs.Infrastructure/
├── Documents/
├── Frontend/
│   ├── public/
│   ├── src/
│   │   ├── app/
│   │   │   ├── core/
│   │   │   └── features/
│   │   │       ├── home/
│   │   │       └── session/
│   │   └── environments/
│   ├── angular.json
│   └── package.json
└── amplify.yml
```

### Backend separation of responsibilities

| Project | Responsibility |
| --- | --- |
| `KtvUpzSongs.Api` | API Gateway Lambda handler, HTTP request/response mapping and dependency injection |
| `KtvUpzSongs.Core` | Domain models, service interfaces, application services, DTOs and ranking logic |
| `KtvUpzSongs.Finalizer` | Dedicated Lambda entry point for session finalization |
| `KtvUpzSongs.Infrastructure` | Concrete DynamoDB repositories, transactional writes, configuration and EventBridge Scheduler integration |

The two Lambda projects reuse the Core and Infrastructure projects while registering the services required by their respective responsibilities. Core defines the business logic and interfaces without relying on the AWS SDK.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and a .NET-capable development environment.
- [Node.js](https://nodejs.org/) (the Amplify build uses Node.js 24) and npm.
- Git.
- An AWS account with permission to provision and deploy the required resources, for backend deployment.
- AWS Lambda .NET tooling or an equivalent Lambda deployment method.
- Postman or another HTTP client for API testing (optional).

## Getting started: local development

### Step 1 — Clone the repository

```bash
git clone https://github.com/calvinsim2/KtvUpzSongs.git
cd KtvUpzSongs
```

### Step 2 — Restore and build the backend

From the repository root:

```bash
dotnet restore Backend/KtvUpzSongs.slnx
dotnet build Backend/KtvUpzSongs.slnx
```

The backend consists of Lambda functions rather than a conventional ASP.NET Core web server. Building the solution alone does not start a local HTTP API. A deployed AWS API (or an equivalent test environment) must be available for the frontend to perform end-to-end operations.

### Step 3 — Configure the API URL

The frontend stores its API base URL in:

- `Frontend/src/environments/environment.development.ts`
- `Frontend/src/environments/environment.ts`

For a separate deployment, update the appropriate configuration with the HTTP API invoke URL, including a stage prefix if applicable.

```typescript
export const environment = {
  production: false,
  apiUrl: 'https://YOUR_API_ID.execute-api.YOUR_REGION.amazonaws.com'
};
```

Configure API Gateway CORS to allow the intended frontend origin, including `http://localhost:4200` during local development.

### Step 4 — Run the Angular frontend

```bash
cd Frontend
npm ci
npm start
```

Open [http://localhost:4200](http://localhost:4200) in a browser.

To build the production frontend:

```bash
npm run build -- --configuration production
```

To run the configured Angular test runner:

```bash
npm test
```

## AWS deployment overview

The AWS services collaborate in the following deployment arrangement.

| AWS service | Deployment role |
| --- | --- |
| IAM | Separate execution roles for API Lambda, Finalizer Lambda and Scheduler |
| DynamoDB | Provision Sessions, Songs and Votes tables with the required keys |
| Lambda — API | Deploy the HTTP API handler |
| Lambda — Finalizer | Deploy the session finalization handler |
| EventBridge Scheduler | Create the schedule group used for one-time finalization schedules |
| API Gateway | Configure HTTP API routes, Lambda integration, invocation permissions and CORS |
| Amplify Hosting | Connect the GitHub repository and build the Angular SPA |
| CloudWatch Logs | Inspect Lambda invocation logs and troubleshoot errors |

### Suggested deployment sequence

1. Create the DynamoDB tables and grant the respective Lambda execution roles only the required access.
2. Deploy the Finalizer Lambda, then create the EventBridge Scheduler execution role with permission to invoke it. Create the schedule group `ktvupzsongs`.
3. Deploy the API Lambda with DynamoDB and scheduling permissions (including the appropriate permission to pass the Scheduler role).
4. Configure the API Lambda's environment variables with the Finalizer and Scheduler role ARNs. Set the table-name variables in the Lambda configurations as needed.
5. Configure the HTTP API routes, integration permissions and CORS. Verify the endpoints with Postman.
6. Update the Angular production environment API URL for the deployment.
7. Connect the repository's `main` branch to Amplify Hosting using the existing root `amplify.yml` monorepo build configuration. It uses `Frontend` as the app root and `dist/ktvupzsongs-ui/browser` as its artifact directory.
8. Configure an SPA rewrite to `index.html` for client-side routes, preserving access to static assets. Verify that opening a shared session URL directly works.
9. Test the entire flow with multiple browsers or phones, including the expiry and finalization stages. Review CloudWatch Logs for failures.

### Lambda configuration

| Environment variable | Used by | Purpose |
| --- | --- | --- |
| `SESSIONS_TABLE` | Both Lambdas | Override the default sessions table name |
| `SONGS_TABLE` | Both Lambdas | Override the default songs table name |
| `VOTES_TABLE` | API Lambda | Override the default votes table name |
| `FINALIZER_LAMBDA_ARN` | API Lambda | Target ARN for session finalization |
| `SCHEDULER_ROLE_ARN` | API Lambda | Role ARN supplied to EventBridge Scheduler |

The DynamoDB table configuration provides the default names listed in the data model. AWS access credentials should never be embedded in Angular source or committed to GitHub.

> Amplify automatically builds and deploys the frontend when configured to do so. Backend Lambda deployment and infrastructure changes are separate; updating the repository does not by itself redeploy those resources.

## Security and concurrency

Several safeguards are implemented to improve correctness in a distributed environment:

- **Server-side deadline and status validation:** Nomination and vote transactions verify that the session is still open and unexpired.
- **Duplicate vote protection:** Vote receipts are conditionally inserted, limiting a participant ID to one vote per song per session.
- **Atomic transactions:** The vote receipt and song vote-count increment are committed together.
- **Idempotent finalization:** Conditional state transitions prevent a completed ranking from being overwritten. A session left in `FINALIZING` can be retried.
- **Input validation:** Session names, song titles, artiste names and participant ID formats are validated.
- **Least-privilege design:** Separate IAM roles can restrict AWS access to the actions needed by each component.

Participant IDs provide lightweight session participation rather than strong identity verification. The application is intended for informal groups of friends, not security-sensitive or high-stakes voting.

## Limitations and future improvements

KtvUpzSongs is a learning project with several opportunities for further improvement:

- **Participant identity:** Browser-local participant IDs can be reset or regenerated. Stronger participant verification would be required for stricter voting integrity.
- **Polling efficiency:** Periodic HTTP refreshes are simple to implement but generate repeated requests. WebSocket-based updates could be explored for larger groups.
- **Finalization timing:** EventBridge schedules have minute-level precision. Final results may appear shortly after voting closes rather than at the exact expiry second.
- **Failure recovery:** Session creation and schedule creation are separate operations. A recovery or reconciliation mechanism could address sessions whose schedule creation fails.
- **Data retention:** Introduce an explicit retention policy and automated cleanup for completed sessions, songs and votes.
- **Delivery and testing:** Extend CI/CD to the Lambda projects, add infrastructure as code, broaden automated integration testing and introduce CloudWatch alarms and cost monitoring.

## Contributors

Project author and maintainer: [@calvinsim2](https://github.com/calvinsim2)

Suggestions, bug reports and improvements are welcome through the repository's Issues and Pull Requests pages.

---

KtvUpzSongs is a practical exploration of AWS serverless development that brings together cloud architecture, .NET application design and a simple, social karaoke experience.
