# KtvUpzSongs — Frontend

**The mobile-responsive Angular interface for KtvUpzSongs, a serverless karaoke song nomination and voting application.**

The frontend allows friends to create a 15-minute KTV session, share its URL, join without registering an account, nominate songs, vote for their favourites and view the final top-three ranking.

It is implemented as a standalone Angular single-page application (SPA), communicating with the .NET 10 API Lambda through Amazon API Gateway and hosted on AWS Amplify Hosting.

[**Try KtvUpzSongs**](https://main.d1ksu8yoe4kl05.amplifyapp.com/) · [Project overview](../README.md)

## Features

- **Session creation:** Create a named KTV session and open its unique, shareable URL.
- **Session participation:** Obtain a participant ID and retain it in browser local storage to restore participation after a page refresh.
- **Song nomination:** Submit song titles and their respective artiste names using validated reactive forms.
- **Song voting:** View current vote counts and vote for preferred songs, with server-side duplicate vote protection.
- **Countdown:** Display the time remaining in the 15-minute voting period.
- **Periodic synchronization:** Refresh session status and nominated songs at 10-second intervals while applicable.
- **Automatic results display:** Switch to the results screen when voting ends and poll until the backend has finalized the ranking.
- **Responsive interface:** Support mobile and desktop browsers with fluid layouts, touch-friendly controls, validation feedback and a consistent dark colour theme.

## Technology stack

| Technology | Purpose |
| --- | --- |
| Angular 22.3 | Standalone components, templates and SPA architecture |
| TypeScript 6.0 | Strongly typed components, services and API contracts |
| Angular Signals | Reactive local state and computed UI values |
| Angular Reactive Forms | Input management and form validation using FormBuilder |
| Angular Router | Home and session routes, dynamic route parameters |
| Angular HttpClient | Typed HTTP requests to the backend API |
| RxJS 7.8 | Asynchronous operations, polling, timers and subscription management |
| HTML and CSS | Layout, responsive styling, UI interaction and feedback |
| Browser localStorage | Retain session-specific participant identity |
| Angular CLI 22.3 / npm | Development, dependency management and production builds |
| Vitest | Configured frontend unit test runner |
| AWS Amplify Hosting / GitHub | Frontend hosting and automated build/deployment |

Dependency version ranges are defined in [package.json](package.json); the lockfile records the installed dependency versions.

## Project structure

```text
Frontend/
├── public/
│   ├── images/                    # Static image assets
│   └── favicon.ico
├── src/
│   ├── app/
│   │   ├── core/
│   │   │   ├── models/
│   │   │   │   ├── session.ts
│   │   │   │   └── song.ts
│   │   │   └── services/
│   │   │       ├── participant-store.ts
│   │   │       ├── session-api.ts
│   │   │       └── song-api.ts
│   │   ├── features/
│   │   │   ├── home/
│   │   │   │   └── home.ts
│   │   │   └── session/
│   │   │       ├── session.ts
│   │   │       ├── song-board/
│   │   │       │   └── song-board.ts
│   │   │       └── session-results/
│   │   │           └── session-results.ts
│   │   ├── app.config.ts
│   │   ├── app.routes.ts
│   │   └── app.ts
│   ├── environments/
│   │   ├── environment.ts
│   │   └── environment.development.ts
│   ├── index.html
│   ├── main.ts
│   └── styles.css
├── angular.json
├── package.json
└── package-lock.json
```

Component templates, stylesheets and test files are omitted from the tree for brevity.

### Key components and services

| Component / service | Responsibility |
| --- | --- |
| [Home](src/app/features/home/home.ts) | Handles the session creation form and displays the link to the created session. |
| [Session](src/app/features/session/session.ts) | Reads the session ID from the route, retrieves session state, restores participant identity, runs the countdown and manages session-status polling. |
| [SongBoard](src/app/features/session/song-board/song-board.ts) | Manages the nomination form, song list, voting actions and song updates. |
| [SessionResults](src/app/features/session/session-results/session-results.ts) | Polls the results endpoint after voting ends and renders the backend's final top-three ranking. |
| [SessionApi](src/app/core/services/session-api.ts) | Encapsulates session creation, retrieval and joining HTTP requests. |
| [SongApi](src/app/core/services/song-api.ts) | Encapsulates song retrieval, nomination, voting and results HTTP requests. |
| [ParticipantStore](src/app/core/services/participant-store.ts) | Saves, restores and removes session-specific participant data in browser local storage. |
| [app.config.ts](src/app/app.config.ts) | Registers application-level providers, including routing and HttpClient. |
| [app.routes.ts](src/app/app.routes.ts) | Defines the application's client-side routes. |

The `core` directory contains shared API services, persistence helpers and TypeScript models. The `features` directory groups components by their application responsibilities.

## How the frontend works

### High-level data flow

```mermaid
flowchart TD
    U["Participant's browser"] --> R["Angular Router"]
    R --> H["Home"]
    R --> S["Session"]
    S -->|"Joined; voting open"| B["SongBoard"]
    S -->|"Voting ended"| F["SessionResults"]
    S <-->|"Save / restore participant ID"| P[("Browser localStorage")]

    H --> SA["SessionApi"]
    S --> SA
    B --> SO["SongApi"]
    F --> SO

    SA --> HTTP["Angular HttpClient"]
    SO --> HTTP
    HTTP <-->|"HTTP requests and JSON responses"| G["Amazon API Gateway"]
    G <--> L[".NET API Lambda"]
    L <-->|"Read / write"| DB[("DynamoDB")]
```

The frontend delegates persistence and business rules to the backend; it does not call DynamoDB or the Finalizer Lambda directly. The Finalizer Lambda, invoked separately through EventBridge Scheduler, persists the definitive results that the frontend retrieves from the API.

### User and session lifecycle

```mermaid
flowchart TD
    A["Open home page"] --> B["Create session"]
    B --> C["Open or share /sessions/:sessionId"]
    C --> D["Fetch session and restore participant ID"]
    D --> E{"Voting open?"}
    E -->|"Yes"| F{"Already joined?"}
    F -->|"No"| G["Join session and save participant ID"]
    G --> H["Nominate songs and vote"]
    F -->|"Yes"| H
    H --> I["Refresh song list and session state"]
    I --> E
    E -->|"No"| J["Display waiting for final results"]
    J --> K["Poll results endpoint"]
    K --> L{"isFinal = true?"}
    L -->|"No"| K
    L -->|"Yes"| M["Display final top-three songs"]
```

### Client-side routing

| Route | Component | Purpose |
| --- | --- | --- |
| `/` | Home | Create a KTV session. |
| `/sessions/:sessionId` | Session | View a specific session, participate and retrieve results. |
| `**` | Redirect to `/` | Handle unknown client-side routes. |

The session creator can share the session page URL with other participants. No dedicated mobile application is required.

## Angular implementation

### Signals and component communication

Angular Signals manage state such as session data, participants, song lists, loading indicators and errors. Computed signals derive values such as the remaining seconds, formatted countdown, voting eligibility and busy state.

The parent `Session` component passes the session ID, participant ID and expiry timestamp to `SongBoard` using required signal inputs. The song board raises a `sessionEnded` output if a local time check or backend response indicates that voting has ended.

Angular's template control flow (`@if`, `@else`, `@for` and `@switch`) is used to render conditional screens, song cards and ranking information.

### Reactive Forms

The application uses `FormBuilder.nonNullable.group()` for the session creation and song nomination forms.

| Field | Validation |
| --- | --- |
| Session name | Required, non-whitespace, maximum 100 characters |
| Song title | Required, non-whitespace, maximum 200 characters |
| Singer name | Required, non-whitespace, maximum 100 characters |

Input values are trimmed before submitting the relevant HTTP requests. Invalid forms and submissions already in progress are prevented in the UI. The API independently validates incoming requests.

### Participant persistence

`ParticipantStore` uses a session-specific local storage key:

```text
ktvupzsongs:participant:<sessionId>
```

The stored join response contains the session ID, participant ID and expiry timestamp. On the initial successful session retrieval, the frontend attempts to restore the participant identity. Expired or invalid identity records are removed, and unavailable browser storage is handled gracefully.

This is lightweight participation, not user authentication. Clearing browser storage may remove the participant identity.

### Countdown and polling

| Operation | Frequency | Behavior |
| --- | --- | --- |
| Countdown | Immediately, then every 1 second | Calculates remaining time from the backend-provided Unix expiry timestamp and browser time. |
| Session status | Immediately, then every 10 seconds | Polls until the backend returns `CLOSED`, using `switchMap` to replace the polling stream when the route's session ID changes. |
| Song list | Initial fetch, then every 10 seconds | Refreshes while the song board is mounted and skips polling ticks when busy. Also refreshes after successful nomination or voting. |
| Final results | Immediately, then every 10 seconds | Polls after voting ends until the backend response has `isFinal: true`. |

Session and results polling use `exhaustMap` to avoid overlapping requests and apply 15-second per-request timeouts. Recoverable errors are handled with `catchError` so polling can continue. The polling and countdown subscriptions use `takeUntilDestroyed` for component-lifecycle cleanup.

The countdown is a user-interface aid, not the authoritative session deadline. The backend enforces the expiry and status conditions even if the browser clock is incorrect or the scheduler has not yet completed finalization.

The results component displays a waiting message during finalization; provisional rankings are not rendered as final results.

### Voting integrity

The song board tracks voted song IDs in memory and disables the corresponding vote controls. If a repeated vote is rejected by the API, the UI marks that song as already voted.

Since the in-memory list is reset when the component is recreated, it is not a durable vote ledger. The API Lambda uses DynamoDB transactions and conditional writes to enforce one vote per participant ID per song and atomically update vote counts.

## Backend API integration

The API services use the base URL configured in the Angular environment files.

| Service | HTTP method | Endpoint |
| --- | --- | --- |
| SessionApi | POST | `/sessions` |
| SessionApi | GET | `/sessions/{id}` |
| SessionApi | POST | `/sessions/{id}/join` |
| SongApi | GET | `/sessions/{id}/songs` |
| SongApi | POST | `/sessions/{id}/songs` |
| SongApi | POST | `/sessions/{id}/songs/{songId}/vote` |
| SongApi | GET | `/sessions/{id}/results` |

The backend additionally exposes `GET /health` for basic API availability checks, although the frontend services do not use that endpoint.

See the [API Lambda documentation](../Backend/src/KtvUpzSongs.Api/) for request examples, response behavior and persistence details.

## Getting started

### Prerequisites

- Node.js 24 and npm (matching the current Amplify build configuration, which installs npm 12.2.2)
- Git
- An operational KtvUpzSongs backend API with CORS configured for the intended frontend origin

### 1. Clone the repository

```bash
git clone https://github.com/calvinsim2/KtvUpzSongs.git
cd KtvUpzSongs/Frontend
```

### 2. Install dependencies

```bash
npm ci
```

### 3. Configure the API base URL

Update the appropriate file under [src/environments](src/environments/):

| File | Purpose |
| --- | --- |
| `environment.development.ts` | Development configuration, selected by the Angular development build |
| `environment.ts` | Production configuration and source import used by the API services |

The URL should point to the appropriate API Gateway HTTP API invoke URL, including its stage prefix if applicable.

Example development configuration:

```typescript
export const environment = {
  production: false,
  apiUrl: 'https://YOUR_API_ID.execute-api.YOUR_REGION.amazonaws.com'
};
```

Angular's [angular.json](angular.json) configuration replaces the environment file for development builds. Production builds use `environment.ts`.

For local development, configure API Gateway CORS to allow `http://localhost:4200`. For a hosted deployment, allow the actual frontend origin. Do not embed AWS credentials or secrets in Angular environment files: frontend configuration is included in client-side assets.

### 4. Start the development server

```bash
npm start
```

Open [http://localhost:4200](http://localhost:4200).

The development server reloads the application as source files change. The frontend still needs access to a functioning backend API for session and voting operations.

### 5. Build and test

Create the production build:

```bash
npm run build -- --configuration production
```

The browser build output used by Amplify is:

```text
dist/ktvupzsongs-ui/browser/
```

Run the configured unit test runner:

```bash
npm test
```

## AWS Amplify Hosting

The Angular application is deployed using AWS Amplify Hosting and its GitHub repository integration.

```mermaid
flowchart LR
    A["GitHub main branch"] --> B["AWS Amplify build"]
    B --> C["npm ci"]
    C --> D["Angular production build"]
    D --> E["Static browser artifacts"]
    E --> F["Amplify Hosting"]
    F --> G["Users' browsers"]
```

The root [amplify.yml](../amplify.yml) contains the monorepo build specification:

| Setting | Configured value |
| --- | --- |
| Application root | `Frontend` |
| Node.js version | 24 |
| npm version | 12.2.2 |
| Dependency installation | `npm ci --cache .npm --prefer-offline` |
| Build command | `npm run build -- --configuration production` |
| Artifact directory | `dist/ktvupzsongs-ui/browser` |
| Cached dependency downloads | `.npm/**/*` |

When automatic builds are enabled for the connected branch, appropriate GitHub pushes trigger a new frontend build and deployment.

The hosting environment must also provide an SPA fallback to `index.html` for Angular routes such as `/sessions/:sessionId`. This enables participants to open shared URLs directly and refresh session pages without a hosting-layer 404. Preserve normal requests for static assets.

Amplify frontend deployment does not automatically deploy the API Lambda, Finalizer Lambda or DynamoDB infrastructure.

## Testing checklist

Use a test backend or disposable sessions; creating and modifying sessions writes application data and creates EventBridge schedules.

- Create a session with a valid name and open the session link.
- Open the same link in a second browser or private browsing window and join the session.
- Nominate songs and verify that they appear on both clients after refresh or polling.
- Vote for a song and verify its vote count changes.
- Attempt a repeat vote with the same participant ID and verify it is not counted twice.
- Refresh the session page and verify the participant identity is restored if still valid.
- Wait for expiry and check that nomination and vote controls are removed.
- Verify that the waiting screen transitions to the final top-three ranking after backend finalization.
- Test the empty-results state, unavailable API responses and a narrow mobile viewport.
- Open a hosted session URL directly to verify SPA routing and CORS.

## Limitations and future improvements

- Participant IDs are stored locally rather than tied to authenticated user accounts.
- Updates are polling-based; WebSocket-based notifications could reduce repeated requests and improve synchronization.
- Additional automated component and end-to-end tests would improve regression coverage.
- Availability of session creation, voting and final results depends on the backend API and scheduled finalization.

## Related documentation

- [KtvUpzSongs project overview](../README.md)
- [API Lambda](../Backend/src/KtvUpzSongs.Api/)
- [Finalizer Lambda](../Backend/src/KtvUpzSongs.Finalizer/)
- [AWS architecture and component documentation](../Documents/)
