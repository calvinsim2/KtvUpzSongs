import {
    Component,
    computed,
    DestroyRef,
    inject,
    OnInit,
    signal,
} from '@angular/core';

import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import {
    catchError,
    distinctUntilChanged,
    EMPTY,
    exhaustMap,
    filter,
    finalize,
    map,
    of,
    switchMap,
    takeUntil,
    takeWhile,
    timer,
    timeout
} from 'rxjs';

import { SessionApi } from '../../core/services/session-api';
import { ParticipantStore } from '../../core/services/participant-store';
import { SongBoard } from './song-board/song-board';
import { SessionResults } from './session-results/session-results';

import {
    SessionResponse,
    JoinSessionResponse
} from '../../core/models/session';

@Component({
    imports: [RouterLink, SongBoard, SessionResults],
    selector: 'app-session',
    styleUrl: './session.css',
    templateUrl: './session.html',
})
export class Session implements OnInit {

    private readonly route = inject(ActivatedRoute);
    private readonly sessionApi = inject(SessionApi);
    private readonly participantStore = inject(ParticipantStore);
    private readonly destroyRef = inject(DestroyRef);

    readonly session = signal<SessionResponse | null>(null);
    readonly participant = signal<JoinSessionResponse | null>(null);

    readonly loading = signal(false);
    readonly joining = signal(false);
    readonly error = signal<string | null>(null);
    readonly warning = signal<string | null>(null);

    private readonly now = signal(Date.now());

    private readonly sessionEnded = signal(false);

    readonly remainingSeconds = computed(() => {
        const currentSession = this.session();

        if (!currentSession) {
            return 0;
        }

        return Math.max(0,
            Math.ceil((currentSession.expiresAt * 1000 - this.now()) / 1000)
        );
    });

    readonly countdown = computed(() => {

    const totalSeconds = this.remainingSeconds();

    const minutes = Math.floor(totalSeconds / 60);
    const seconds = totalSeconds % 60;

    return `${String(minutes).padStart(2, '0')}:` +
           `${String(seconds).padStart(2, '0')}`;
    
    });

    readonly canVote = computed(() => {

    const currentSession = this.session();

    return currentSession !== null &&
           currentSession.status === 'OPEN' &&
           currentSession.isOpen &&
           !this.sessionEnded() &&
           this.remainingSeconds() > 0;
    });

    readonly pollError = signal<string | null>(null);

    ngOnInit(): void {
    this.startCountdown();
    this.route.paramMap.pipe(map(params => params.get('sessionId')),
                             distinctUntilChanged(),
        switchMap(sessionId => {
            this.session.set(null);
            this.participant.set(null);
            this.error.set(null);
            this.warning.set(null);
            this.pollError.set(null);
            this.sessionEnded.set(false);

            if (!sessionId) {
                this.error.set('Invalid session ID.');
                return of(null);
            }

            this.loading.set(true);

            return timer(0, 10000).pipe(
                exhaustMap(() =>
                    this.sessionApi.getSession(sessionId).pipe(
                        timeout(15000),
                        catchError(err => {
                            this.pollError.set(
                                err.status === 404
                                    ? 'Session not found.'
                                    : 'Unable to refresh session. Retrying...'
                            );

                            return EMPTY;
                        }),

                        finalize(() => this.loading.set(false))
                    )
                ),

                takeWhile(response => response.status !== 'CLOSED', true)
            );
        }),

        takeUntilDestroyed(this.destroyRef)

    ).subscribe(response => {

        if (!response) {
            return;
        }

        // Restore participant identity only on initial retrieval.
        if (!this.session()) {
            this.participant.set(this.participantStore.get(response.sessionId));
        }

        this.session.set(response);
        this.pollError.set(null);
    });

  }

    joinSession(): void {

        const currentSession = this.session();

        if (!currentSession ||
            !this.canVote() ||
            Date.now() >= currentSession.expiresAt * 1000 ||
            this.participant() ||
            this.joining()) {

            return;

        }

        const sessionId = currentSession.sessionId;

        this.joining.set(true);
        this.error.set(null);
        this.warning.set(null);

        this.sessionApi.joinSession(sessionId).pipe(

            takeUntil(
                this.route.paramMap.pipe(
                    filter(params =>
                        params.get('sessionId') !== sessionId
                    )
                )
            ),

            takeUntilDestroyed(this.destroyRef),

            finalize(() => this.joining.set(false))

        ).subscribe({

            next: response => {

                this.participant.set(response);

                const saved = this.participantStore.save(response);

                if (!saved) {
                    this.warning.set(
                        'Participant identity could not be saved. ' +
                        'Refreshing may require joining again.'
                    );
                }
            },

            error: err => {
                if (err.status === 409) {
                  this.onSessionEnded();
                  this.error.set('Session has ended.');

            } else {
                this.error.set('Unable to join session.');

            }
        }
      });
    }

  onSessionEnded(): void {

    this.session.update(session =>
        session
            ? { ...session, isOpen: false }
            : null
    );

    this.error.set('Session has ended.');
  }
  
  private startCountdown(): void {

    timer(0, 1000).pipe(

        takeUntilDestroyed(this.destroyRef)

    ).subscribe(() => {

        this.now.set(Date.now());

    });
  }

}